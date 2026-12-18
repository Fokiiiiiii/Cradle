use anyhow::{bail, Context, Result};
use sha1::{Digest, Sha1};
use std::{collections::{HashMap, HashSet}, env, fs, io::{ErrorKind, Read}, path::{Path, PathBuf}, process::{Command, Stdio},
          time::{Duration, Instant}};

#[allow(dead_code)]
mod local {
    pub fn root() -> anyhow::Result<std::path::PathBuf> {
        Ok(std::env::temp_dir().join("ascnet-moddetect"))
    }
}

#[allow(dead_code)]
mod bundle {
    include!("../../../AscNet.Launcher/src/bundle.rs");
    include!("matrix_audit.rs");
    include!("lua_detect.rs");
}

const LOGICAL: &str = "assets/temp/lua/matrix.ab";

fn verify(path: &Path) -> Result<()> {
    let name = bundle::bundle_name(path).with_context(|| format!("read bundle {}", path.display()))?;
    if name.as_deref() != Some(LOGICAL) {
        bail!("unexpected bundle logical name in {}: {:?}", path.display(), name);
    }
    Ok(())
}

fn fingerprint(data: &[u8]) -> String { format!("{:x}", Sha1::digest(data)) }

/// The matrix index the game uses: `index` (downloaded, a full snapshot on 4.9) or else `InPkgIndex`.
struct LoadedIndex {
    index: bundle::MatrixIndex,
    /// SHA-1 of the index file: backups and the detector's cache are tied to it.
    hash: String,
    source: &'static str,
    /// Files of the mandatory download groups (4.9 document index), when the index lists them.
    required: Option<HashSet<String>>,
}

fn load_matrix_index(root: &Path) -> Result<LoadedIndex> {
    let mut errors = Vec::new();
    let (mut denied, mut unknown) = (false, false);
    for source in ["index", "InPkgIndex"] {
        let path = root.join(source);
        match fs::symlink_metadata(&path) {
            Err(error) if error.kind() == ErrorKind::NotFound => continue,
            Err(error) => {
                denied |= error.kind() == ErrorKind::PermissionDenied;
                diag(format!("detect index {source} not accessible: {error}"));
                errors.push(format!("{source}: {error}"));
                continue;
            }
            Ok(_) => {}
        }
        let data = match bundle::read_bounded(&path) {
            Ok(data) => data,
            Err(error) => {
                denied |= permission_denied(&error);
                diag(format!("detect index {source} unreadable: {error:#}"));
                errors.push(format!("{source}: {error:#}"));
                continue;
            }
        };
        match bundle::read_matrix_index(&data) {
            Ok((index, required)) => return Ok(LoadedIndex { index, hash: fingerprint(&data), source, required }),
            Err(error) => {
                let damage = bundle::index_damage(&data);
                let shown = damage.as_ref().map_or_else(|| format!("{error:#}"), |damage| damage.describe());
                diag(format!("detect index {source} unreadable ({} bytes): {shown}; decoder: {error:#}", data.len()));
                // An index the game is still downloading or rewriting: the folder is mid-update, so neither it nor the
                // other (older) index may be trusted to name the files there now.
                if damage.as_ref().is_some_and(|damage| damage.incomplete()) {
                    bail!("the game index {source} is incomplete ({shown}): the game is still downloading or updating; {FINISH_DOWNLOAD}");
                }
                unknown = true;
                errors.push(format!("{source}: {shown}"));
            }
        }
    }
    if denied { bail!("{NO_ACCESS}: {}", errors.join("; ")); }
    if unknown { bail!("{UNKNOWN_INDEX}: {}", errors.join("; ")); }
    if !errors.is_empty() { bail!("no readable matrix index: {}", errors.join("; ")); }
    bail!("no readable matrix index: index and InPkgIndex missing; {FINISH_DOWNLOAD}")
}

/// Whether an error (or one of its causes) is the file system refusing access.
fn permission_denied(error: &anyhow::Error) -> bool {
    error.chain().any(|cause| cause.downcast_ref::<std::io::Error>().is_some_and(|io| io.kind() == ErrorKind::PermissionDenied))
}

fn load_index(root: &Path) -> Result<(Vec<bundle::Entry>, String)> {
    let loaded = load_matrix_index(root)?;
    let rows = match loaded.index {
        bundle::MatrixIndex::Files(rows) => rows,
        bundle::MatrixIndex::Logical(entry) => vec![entry],
    };
    Ok((rows, loaded.hash))
}

/// One diagnostic line for the exported logs (modctl traces `CRADLE_DIAG` lines and keeps them out of the result).
fn diag(message: impl AsRef<str>) {
    let text: String = message.as_ref().chars().map(|c| if c.is_control() { ' ' } else { c }).take(1000).collect();
    eprintln!("CRADLE_DIAG {text}");
}

/// A name from an index or a file listing, made safe to print on one line.
fn shown(name: &str) -> String {
    name.chars().take(80).map(|c| if c.is_ascii_graphic() { c } else { '?' }).collect()
}

/// Physical bundle names as real indexes have them: `<16 hex>.uab` on 4.9, `<sha1>.uab` on 4.8 (lowercase hex). Only
/// such names are ever joined to the matrix folder or passed to the device scripts, so no other path can be reached.
fn safe_name(name: &str) -> bool {
    let Some(stem) = name.strip_suffix(".uab") else { return false };
    matches!(stem.len(), 16 | 40) && stem.bytes().all(|c| c.is_ascii_digit() || (b'a'..=b'f').contains(&c))
}

fn backup_paths(path: &Path) -> (PathBuf, PathBuf) {
    (PathBuf::from(format!("{}.ascnet-backup", path.display())),
     PathBuf::from(format!("{}.ascnet-backup.meta", path.display())))
}

fn backup_metadata(index_hash: &str, entry: &bundle::Entry) -> String {
    format!("{index_hash}\n{}\n{}\n{}\n{}\n", entry.file, entry.sha1, entry.size, entry.svn)
}

fn atomic_copy_verified(source: &Path, destination: &Path, entry: &bundle::Entry) -> Result<()> {
    let parent = destination.parent().context("destination has no parent")?;
    let temp = parent.join(format!(".ascnet-copy-{}.tmp", uuid::Uuid::new_v4()));
    let result = (|| -> Result<()> {
        let mut input = fs::File::open(source)?;
        let permissions = input.metadata()?.permissions();
        let mut output = fs::OpenOptions::new().write(true).create_new(true).open(&temp)?;
        std::io::copy(&mut input, &mut output)?;
        output.set_permissions(permissions)?;
        output.sync_all()?;
        drop(output);
        if !bundle::matches_entry(&temp, entry)? { bail!("copied bundle does not match index"); }
        fs::rename(&temp, destination)?;
        Ok(())
    })();
    if result.is_err() { let _ = fs::remove_file(temp); }
    result
}

fn write_backup_metadata(metadata: &Path, expected: &str) -> Result<()> {
    use std::io::Write;
    let temporary = metadata.with_extension(format!("meta.{}.tmp", uuid::Uuid::new_v4()));
    let result = (|| -> Result<()> {
        let mut file = fs::OpenOptions::new().write(true).create_new(true).open(&temporary)?;
        file.write_all(expected.as_bytes())?;
        file.sync_all()?;
        drop(file);
        fs::rename(&temporary, metadata)?;
        Ok(())
    })();
    if result.is_err() { let _ = fs::remove_file(&temporary); }
    result
}

fn check_backup(path: &Path, entry: &bundle::Entry, index_hash: &str) -> Result<()> {
    let (backup, metadata) = backup_paths(path);
    if !bundle::matches_entry(&backup, entry)? {
        bail!("backup does not match current index: {}", path.display());
    }
    let expected = backup_metadata(index_hash, entry);
    match fs::read_to_string(&metadata) {
        Ok(saved) if saved == expected => {}
        Ok(saved) => {
            let saved_fields = saved.split_once('\n');
            let expected_fields = expected.split_once('\n');
            if !matches!((saved_fields, expected_fields), (Some((old, actual)), Some((_, wanted))) if !old.is_empty() && actual == wanted) {
                bail!("backup does not match current index: {}", path.display());
            }
            write_backup_metadata(&metadata, &expected)?;
        }
        Err(error) if error.kind() == ErrorKind::NotFound => {
            // Older releases saved only the original bundle. Its index hash and size were checked above.
            write_backup_metadata(&metadata, &expected)?;
        }
        Err(error) => return Err(error.into()),
    }
    Ok(())
}

fn prepare_backup(path: &Path, entry: &bundle::Entry, index_hash: &str) -> Result<()> {
    if !bundle::matches_entry(path, entry)? {
        return check_backup(path, entry, index_hash);
    }
    let (backup, metadata) = backup_paths(path);
    atomic_copy_verified(path, &backup, entry)?;
    write_backup_metadata(&metadata, &backup_metadata(index_hash, entry))?;
    check_backup(path, entry, index_hash)
}

fn restore_backup(path: &Path, entry: &bundle::Entry, index_hash: &str) -> Result<()> {
    if bundle::matches_entry(path, entry)? { return Ok(()); }
    let (backup, metadata) = backup_paths(path);
    check_backup(path, entry, index_hash)?;
    atomic_copy_verified(&backup, path, entry)?;
    fs::remove_file(metadata)?;
    fs::remove_file(backup)?;
    Ok(())
}

fn backup_action(root: &Path, name: &str, action: &str, destination: Option<&Path>) -> Result<()> {
    if !safe_name(name) { bail!("invalid bundle name"); }
    let (entries, index_hash) = load_index(root)?;
    let entry = entries.iter().find(|entry| entry.file == name).context("bundle absent from index")?;
    let path = root.join(name);
    let (backup, _) = backup_paths(&path);
    match action {
        "--prepare-backup" => prepare_backup(&path, entry, &index_hash),
        "--stage-original" => {
            let source = if bundle::matches_entry(&path, entry)? { &path } else {
                check_backup(&path, entry, &index_hash)?;
                &backup
            };
            atomic_copy_verified(source, destination.context("missing destination")?, entry)?;
            Ok(())
        }
        "--restore-backup" => restore_backup(&path, entry, &index_hash),
        _ => bail!("invalid backup action"),
    }
}

fn state(path: &Path, entry: &bundle::Entry) -> Result<&'static str> {
    if bundle::matches_entry(path, entry).with_context(|| format!("hash {}", path.display()))? {
        return Ok("original");
    }
    let backup = PathBuf::from(format!("{}.ascnet-backup", path.display()));
    if !bundle::matches_entry(&backup, entry).with_context(|| format!("verify original backup {}", backup.display()))? {
        bail!("bundle and backup do not match index: {}", path.display());
    }
    Ok("modified")
}

// User-facing endings of a failed detection (the launcher maps them by substring: keep them stable).
const FINISH_DOWNLOAD: &str = "open the game once, finish its data download, then try again";
const IN_PACKAGE: &str = "the Lua bundle is only inside the game app (in-package, no copy in its data folder); \
                          open the game once and try again, and export the logs if this stays";
const MISMATCH: &str = "the game Lua bundle does not match the game index and no saved original matches it";
const AMBIGUOUS: &str = "more than one game file is the Lua bundle and none of them can be ruled out";
const NO_ACCESS: &str = "the game folder cannot be read by Shizuku (permission denied)";
const UNKNOWN_INDEX: &str = "the game index is in a format this MOD checker does not know";
const SCAN_CONTINUE: &str = "apply MODs again to continue where it stopped";

/// Where a game app (APK) keeps its own matrix index: 4.9 `InPkgIndex`, 4.8 `index`.
const PACKAGE_INDEXES: [&str; 2] = ["assets/resource/matrix/InPkgIndex", "assets/resource/matrix/index"];
const MAX_PACKAGE_INDEX: u64 = 64 * 1024 * 1024;

fn other_source(source: &str) -> &'static str {
    if source == "index" { "InPkgIndex" } else { "index" }
}

fn detect(root: &Path, cache: Option<&Path>, apks: &[PathBuf], budget: Option<Duration>) -> Result<PathBuf> {
    let root = fs::canonicalize(root).with_context(|| format!("matrix directory {}", root.display()))?;
    let loaded = load_matrix_index(&root)?;
    diag(format!("detect index {} format={} rows={} required={}", loaded.source, loaded.index.format(),
        loaded.index.rows().len(), loaded.required.as_ref().map_or("unknown".to_owned(), |names| names.len().to_string())));
    if let Some(cache) = cache {
        if let Some(path) = cached_bundle(&root, cache, &loaded) { return Ok(path); }
    }
    let scan = Scan { started: Instant::now(), budget, progress: cache.map(progress_path) };
    let (path, state) = match &loaded.index {
        bundle::MatrixIndex::Logical(entry) => detect_logical(&root, entry, &loaded, apks)?,
        bundle::MatrixIndex::Files(rows) => detect_files(&root, rows, &loaded, apks, &scan)?,
    };
    if let Some(cache) = cache { remember(cache, &path, &loaded.hash, state); }
    Ok(path)
}

/// How long one detection may scan (setup.sh's rish call ends it after 15 minutes, and the launcher waits 30 for the
/// whole MOD apply) and where the names it checked are kept, so that the next attempt goes on from there.
struct Scan {
    started: Instant,
    budget: Option<Duration>,
    progress: Option<PathBuf>,
}

impl Scan {
    fn over(&self) -> bool { self.budget.is_some_and(|budget| self.started.elapsed() >= budget) }
}

/// The scan budget in seconds from `CRADLE_DETECT_BUDGET` (the device script sets it), or none: no limit.
fn scan_budget() -> Option<Duration> {
    let text = env::var("CRADLE_DETECT_BUDGET").ok()?;
    match text.parse::<u64>() {
        Ok(seconds) if (1..=86_400).contains(&seconds) => Some(Duration::from_secs(seconds)),
        _ => {
            diag(format!("detect budget {} ignored: not 1-86400 seconds", shown(&text)));
            None
        }
    }
}

fn progress_path(cache: &Path) -> PathBuf { PathBuf::from(format!("{}.scan", cache.display())) }

const PROGRESS_HEADER: &str = "cradle-detect-scan 1";

/// Files an earlier, unfinished scan of this very index found not to be the Lua bundle. Anything else (another index,
/// a damaged file) starts the scan over.
fn checked_before(progress: &Path, index_hash: &str) -> HashSet<String> {
    let Ok(text) = fs::read_to_string(progress) else { return HashSet::new() };
    let mut lines = text.lines();
    if lines.next() != Some(PROGRESS_HEADER) || lines.next() != Some(index_hash) {
        diag("detect scan progress is for another game index or unusable; scanning from the start");
        return HashSet::new();
    }
    lines.filter(|name| safe_name(name)).map(str::to_owned).collect()
}

fn save_progress(progress: &Path, index_hash: &str, checked: &HashSet<String>) -> Result<()> {
    use std::io::Write;
    let mut names: Vec<_> = checked.iter().map(String::as_str).collect();
    names.sort_unstable();
    let temporary = PathBuf::from(format!("{}.{}.tmp", progress.display(), uuid::Uuid::new_v4()));
    let result = (|| -> Result<()> {
        if let Some(parent) = progress.parent() { fs::create_dir_all(parent)?; }
        let mut file = fs::OpenOptions::new().write(true).create_new(true).open(&temporary)?;
        file.write_all(format!("{PROGRESS_HEADER}\n{index_hash}\n{}\n", names.join("\n")).as_bytes())?;
        file.sync_all()?;
        drop(file);
        fs::rename(&temporary, progress)?;
        Ok(())
    })();
    if result.is_err() { let _ = fs::remove_file(&temporary); }
    result
}

/// A finished scan (whatever it found) leaves no progress behind.
fn forget_progress(scan: &Scan) {
    if let Some(progress) = &scan.progress {
        match fs::remove_file(progress) {
            Ok(()) => diag("detect scan progress of an earlier attempt removed"),
            Err(error) if error.kind() == ErrorKind::NotFound => {}
            Err(error) => diag(format!("detect scan progress not removed: {error}")),
        }
    }
}

/// The cache only saves the next scan: failing to write it never fails a detection.
fn remember(cache: &Path, path: &Path, index_hash: &str, state: &str) {
    if let Err(error) = write_cache(cache, path, index_hash, state) {
        diag(format!("detect cache not saved: {error:#}"));
    }
}

/// The bundle the last detection or install recorded, if it is still the verified Lua bundle of this index.
fn cached_bundle(root: &Path, cache: &Path, loaded: &LoadedIndex) -> Option<PathBuf> {
    let Ok(data) = fs::read_to_string(cache) else { return None };
    let fields: Vec<_> = data.lines().collect();
    if fields.len() != 4 || !safe_name(fields[0]) {
        diag("detect cache unusable: malformed; scanning");
        return None;
    }
    if fields[1] != loaded.hash {
        diag(format!("detect cache names {} for another game index; scanning", fields[0]));
        return None;
    }
    let Some(entry) = loaded.index.rows().iter().find(|entry| entry.file == fields[0]) else {
        diag(format!("detect cache names {}, which the game index no longer lists; scanning", fields[0]));
        return None;
    };
    let path = root.join(fields[0]);
    let checked = (|| -> Result<Option<&'static str>> {
        verify(&path)?;
        let current = state(&path, entry)?;
        let digest = fingerprint(&bundle::read_bounded(&path)?);
        Ok((fields[2] == current && fields[3] == digest).then_some(current))
    })();
    match checked {
        Ok(Some(current)) => {
            remember(cache, &path, &loaded.hash, current);
            diag(format!("detect cache hit {} state={current}", fields[0]));
            Some(path)
        }
        Ok(None) => {
            diag(format!("detect cached bundle {} changed since it was recorded; scanning", fields[0]));
            None
        }
        Err(error) => {
            diag(format!("detect cached bundle {} rejected: {error:#}; scanning", fields[0]));
            None
        }
    }
}

/// 4.8: the index names the Lua bundle's file; it only has to be there and verified.
fn detect_logical(root: &Path, entry: &bundle::Entry, loaded: &LoadedIndex, apks: &[PathBuf]) -> Result<(PathBuf, &'static str)> {
    if !safe_name(&entry.file) {
        diag(format!("detect rejected 4.8 index entry {}: not a game bundle name", shown(&entry.file)));
        bail!("the game index names an unexpected Lua bundle file: {}", shown(&entry.file));
    }
    let path = root.join(&entry.file);
    match fs::symlink_metadata(&path) {
        Err(error) if error.kind() == ErrorKind::NotFound => {
            let packaged = packaged_rows(root, loaded, apks);
            let in_package = packaged.as_ref()
                .is_some_and(|(rows, _)| rows.get(&entry.file).is_some_and(|sha| sha.eq_ignore_ascii_case(&entry.sha1)));
            diag(format!("detect absent {} format=4.8 package_index={} in_package={in_package}", entry.file,
                packaged.as_ref().map_or("unavailable", |(_, source)| source.as_str())));
            if in_package { bail!("{IN_PACKAGE} ({})", entry.file); }
            bail!("no Lua bundle in the game folder: {} is not there yet; {FINISH_DOWNLOAD}", entry.file);
        }
        Err(error) => {
            diag(format!("detect rejected {}: {error}", entry.file));
            return Err(error).with_context(|| format!("inspect {}", path.display()));
        }
        Ok(meta) if !meta.is_file() => {
            diag(format!("detect rejected {}: not a regular file", entry.file));
            bail!("the game Lua bundle {} is not a regular file", entry.file);
        }
        Ok(_) => {}
    }
    match bundle::bundle_name(&path) {
        Ok(Some(name)) if name == LOGICAL => {}
        other => {
            let found = match other { Ok(name) => format!("holds {name:?}"), Err(error) => format!("{error:#}") };
            diag(format!("detect rejected {}: {found}", entry.file));
            bail!("{MISMATCH}: {} {found}", entry.file);
        }
    }
    match state(&path, entry) {
        Ok(status) => {
            diag(format!("detect chose {} format=4.8 state={status}", entry.file));
            Ok((path, status))
        }
        Err(error) => {
            diag(format!("detect rejected {}: {error:#}", entry.file));
            bail!("{MISMATCH}: {error:#}");
        }
    }
}

/// A file that claims the Lua asset and verifies against its index row.
struct Hit {
    path: PathBuf,
    state: &'static str,
    /// Listed in the index the game uses (not only in the other one).
    current: bool,
}

/// 4.9: open every listed bundle in the folder (largest first) and keep those named as the Lua matrix.
fn detect_files(root: &Path, rows: &[bundle::Entry], loaded: &LoadedIndex, apks: &[PathBuf], scan: &Scan) -> Result<(PathBuf, &'static str)> {
    // The rows of the other index too: a file listed only there may still be the one in the folder. They rank below the
    // rows of the index the game uses, which on 4.9 is a full snapshot (a file it omits is obsolete).
    let other = extra_entries(root, loaded.source, rows);
    let mut candidates = Vec::new();
    let mut absent: HashSet<&str> = HashSet::new();
    let (mut not_bundle, mut bad_names, mut absent_other, mut odd, mut denied) = (0usize, 0usize, 0usize, 0usize, 0usize);
    let (mut empty, mut empty_other) = (0usize, 0usize);
    let mut bad_samples = Vec::new();
    for (entry, current) in rows.iter().map(|entry| (entry, true)).chain(other.iter().map(|entry| (entry, false))) {
        if !entry.file.ends_with(".uab") {
            not_bundle += 1;
            continue;
        }
        if !safe_name(&entry.file) {
            bad_names += 1;
            if bad_samples.len() < 3 { bad_samples.push(shown(&entry.file)); }
            continue;
        }
        let path = root.join(&entry.file);
        match fs::symlink_metadata(&path) {
            // A file the game has created but not written yet: being downloaded when the index the game uses lists it, a
            // leftover the game will never finish when only the other one does. Neither can be the Lua bundle.
            Ok(meta) if meta.is_file() && meta.len() == 0 => {
                if entry.size == 0 {} else if current { empty += 1; } else { empty_other += 1; }
            }
            Ok(meta) if meta.is_file() => candidates.push((meta.len(), path, entry, current)),
            Err(error) if error.kind() == ErrorKind::NotFound => {
                if current { absent.insert(entry.file.as_str()); } else { absent_other += 1; }
            }
            Err(error) if error.kind() == ErrorKind::PermissionDenied => {
                denied += 1;
                if denied <= 3 { diag(format!("detect rejected {}: {error}", entry.file)); }
            }
            other => {
                odd += 1;
                if odd <= 3 {
                    let reason = match other { Ok(_) => "not a regular file".to_owned(), Err(error) => error.to_string() };
                    diag(format!("detect rejected {}: {reason}", entry.file));
                }
            }
        }
    }
    if bad_names > 0 {
        diag(format!("detect rejected {bad_names} bundle names that are not <16 or 40 hex>.uab, e.g. {}", bad_samples.join(", ")));
    }
    candidates.sort_by_key(|(size, ..)| std::cmp::Reverse(*size));
    eprintln!("Scanning {} bundle candidates", candidates.len());
    diag(format!("detect rows {}={} {}={} not_bundle={not_bundle} bad_names={bad_names} on_disk={} absent={} empty={empty} empty_other_index={empty_other} \
        absent_other_index={absent_other} permission_denied={denied} not_regular_or_inaccessible={odd} budget={}",
        loaded.source, rows.len(), other_source(loaded.source), other.len(), candidates.len(), absent.len(),
        scan.budget.map_or("none".to_owned(), |budget| format!("{}s", budget.as_secs()))));
    if candidates.is_empty() && denied > 0 {
        bail!("{NO_ACCESS}: {denied} game files could not be opened");
    }
    let mut checked = scan.progress.as_deref().map_or_else(HashSet::new, |progress| checked_before(progress, &loaded.hash));
    let resumed = candidates.iter().filter(|(_, path, ..)| path.file_name().is_some_and(|name| checked.contains(&*name.to_string_lossy()))).count();
    if resumed > 0 { diag(format!("detect resumed: {resumed} game files were checked by an earlier attempt and are skipped")); }
    let mut hits = Vec::new();
    let mut rejected = Vec::new();
    let (mut named, mut unreadable, mut unreadable_current, mut partial, mut opened, mut read) = (0usize, 0usize, 0usize, 0usize, 0usize, 0u64);
    let total = candidates.len();
    let began = Instant::now();
    let mut stopped = None;
    for (number, (size, path, entry, current)) in candidates.into_iter().enumerate() {
        if number % 1000 == 0 {
            diag(format!("detect progress {}/{total} opened={opened} read_kib={} elapsed_ms={}", number + 1, read / 1024, began.elapsed().as_millis()));
        }
        if checked.contains(&entry.file) { continue; }
        if opened > 0 && scan.over() {
            stopped = Some(number);
            break;
        }
        opened += 1;
        match bundle::scan_bundle_name(&path, &mut read) {
            Ok(Some(name)) if name == LOGICAL => {
                named += 1;
                let source = if current { loaded.source } else { other_source(loaded.source) };
                match state(&path, entry) {
                    Ok(status) => {
                        diag(format!("detect candidate {} source={source} state={status} size={size} svn={}", entry.file, entry.svn));
                        hits.push(Hit { path, state: status, current });
                    }
                    Err(error) => {
                        diag(format!("detect rejected {} source={source}: {error:#}", entry.file));
                        rejected.push(format!("{}: {error:#}", entry.file));
                    }
                }
            }
            Ok(_) => { checked.insert(entry.file.clone()); }
            Err(error) => {
                if permission_denied(&error) { denied += 1; }
                unreadable += 1;
                if current { unreadable_current += 1; }
                // Shorter than its index row: a download in progress (a changed Lua bundle may differ in size, but is whole).
                if size < entry.size { partial += 1; }
                if unreadable <= 5 { diag(format!("detect unreadable {} ({size} of {} bytes): {error:#}", entry.file, entry.size)); }
            }
        }
    }
    let elapsed = began.elapsed();
    diag(format!("detect scanned lua_named={named} eligible={} unreadable={unreadable} partial={partial} permission_denied={denied} \
        opened={opened} read_kib={} elapsed_ms={} per_file_us={}", hits.len(), read / 1024, elapsed.as_millis(),
        if opened == 0 { 0 } else { elapsed.as_micros() / opened as u128 }));
    if let Some(number) = stopped {
        let unchecked = total - number;
        if hits.iter().filter(|hit| hit.current).count() == 1 {
            // Only a second Lua bundle could still turn up among the rest; one verified file of the index the game uses is
            // what a whole scan would choose too, unless that improbable second one exists.
            diag(format!("detect scan budget reached with one verified Lua bundle; {unchecked} smaller files not checked"));
            forget_progress(scan);
            return choose(hits);
        }
        let done = checked.len();
        let saved = match scan.progress.as_deref().map(|progress| save_progress(progress, &loaded.hash, &checked)) {
            Some(Ok(())) => "saved",
            Some(Err(error)) => {
                diag(format!("detect scan progress not saved: {error:#}"));
                "not saved"
            }
            None => "not saved",
        };
        diag(format!("detect scan budget reached after {} s: {done} of {total} game files checked ({saved}), {unchecked} left",
            scan.started.elapsed().as_secs()));
        bail!("checking the game files takes long on this phone ({done} of {total} checked, progress {saved}); {SCAN_CONTINUE}");
    }
    forget_progress(scan);
    if !hits.is_empty() {
        return choose(hits);
    }
    if named > 0 {
        bail!("{MISMATCH}: {}", rejected.join("; "));
    }
    if denied > 0 {
        bail!("{NO_ACCESS}: {denied} game files could not be opened");
    }
    let unlisted = unlisted_lua_bundles(root, rows, &other, scan);
    if !unlisted.is_empty() {
        for name in &unlisted { diag(format!("detect unlisted {name}: names the Lua asset but no index lists it")); }
        bail!("the Lua bundle {} is not in the game index yet; {FINISH_DOWNLOAD}", unlisted.join(", "));
    }
    // Only files of the index the game uses: a damaged leftover listed only in the other index is never downloaded again,
    // so finishing the download could not help.
    if unreadable_current + empty > 0 {
        let still = if empty > 0 { format!(", {empty} are still empty") } else { String::new() };
        bail!("no Lua bundle in the game folder ({unreadable_current} game files could not be read{still}); {FINISH_DOWNLOAD}");
    }
    missing_lua(root, rows, &absent, loaded, apks)
}

/// No file in the folder is the Lua bundle. Rows of the index that are not in the folder are either still to be
/// downloaded or held by the game app itself (same SHA-1 in its packaged index and not flagged as download-only); the
/// Lua bundle is one of them. Only when nothing needed is left to download can it be only inside the app.
fn missing_lua<T>(root: &Path, rows: &[bundle::Entry], absent: &HashSet<&str>, loaded: &LoadedIndex, apks: &[PathBuf]) -> Result<T> {
    let packaged = packaged_rows(root, loaded, apks);
    let (mut in_package, mut to_download, mut optional) = (0usize, 0usize, 0usize);
    let mut samples = Vec::new();
    for row in rows {
        let missing = if row.file.ends_with(".uab") {
            absent.contains(row.file.as_str())
        } else {
            plain_name(&row.file) && fs::symlink_metadata(root.join(&row.file)).is_err_and(|error| error.kind() == ErrorKind::NotFound)
        };
        if !missing { continue; }
        let held = row.flag == 0 && packaged.as_ref()
            .is_some_and(|(table, _)| table.get(&row.file).is_some_and(|sha| sha.eq_ignore_ascii_case(&row.sha1)));
        if held {
            in_package += 1;
        } else if loaded.required.as_ref().map_or(true, |names| names.contains(&row.file)) {
            to_download += 1;
            if samples.len() < 3 { samples.push(shown(&row.file)); }
        } else {
            optional += 1;
        }
    }
    diag(format!("detect lua_missing package_index={} absent_in_package={in_package} absent_to_download={to_download} \
        absent_optional={optional}{}", packaged.as_ref().map_or("unavailable", |(_, source)| source.as_str()),
        if samples.is_empty() { String::new() } else { format!(" e.g. {}", samples.join(", ")) }));
    if to_download > 0 {
        let held = if loaded.source == "InPkgIndex" {
            "still to download: the game has not downloaded its file index yet"
        } else if packaged.is_some() { "still to download" } else { "still to download, or inside the game app" };
        bail!("no Lua bundle in the game folder ({to_download} needed game files are not in it: {held}); {FINISH_DOWNLOAD}");
    }
    if packaged.is_some() && in_package > 0 {
        diag("detect lua_in_package: the Lua bundle is one of the files only the game app holds");
        bail!("{IN_PACKAGE} ({in_package} game files are only in the app)");
    }
    bail!("no Lua bundle in the game folder; {FINISH_DOWNLOAD}")
}

/// A single plain file name (no folder, no leading dot), as the non-bundle rows of an index have.
fn plain_name(name: &str) -> bool {
    !name.is_empty() && !name.starts_with('.') && name.len() <= 128
        && name.bytes().all(|b| b.is_ascii_alphanumeric() || b"._-".contains(&b))
}

/// Several files claim the Lua asset: one listed in the index the game uses beats leftovers listed only in the other.
fn choose(mut hits: Vec<Hit>) -> Result<(PathBuf, &'static str)> {
    let name = |hit: &Hit| hit.path.file_name().map_or_else(String::new, |name| name.to_string_lossy().into_owned());
    if hits.len() > 1 && hits.iter().filter(|hit| hit.current).count() == 1 {
        for stale in hits.iter().filter(|hit| !hit.current) {
            diag(format!("detect ignored {}: listed only in the other index, not in the one the game uses (stale leftover)", name(stale)));
        }
        hits.retain(|hit| hit.current);
    }
    if hits.len() != 1 {
        let names: Vec<_> = hits.iter().map(name).collect();
        diag(format!("detect ambiguous: {}", names.join(", ")));
        bail!("{AMBIGUOUS}: {}", names.join(", "));
    }
    let hit = hits.remove(0);
    diag(format!("detect chose {} state={}", name(&hit), hit.state));
    Ok((hit.path, hit.state))
}

/// Rows of the other index file that the index in use does not list.
fn extra_entries(root: &Path, source: &str, used: &[bundle::Entry]) -> Vec<bundle::Entry> {
    let name = other_source(source);
    let path = root.join(name);
    if !path.exists() { return Vec::new(); }
    let rows = match bundle::read_bounded(&path).and_then(|data| bundle::read_matrix_index(&data)) {
        Ok((bundle::MatrixIndex::Files(rows), _)) => rows,
        Ok((bundle::MatrixIndex::Logical(_), _)) => {
            diag(format!("detect index {name} is a 4.8 index; ignored"));
            return Vec::new();
        }
        Err(error) => {
            diag(format!("detect index {name} unreadable: {error:#}"));
            return Vec::new();
        }
    };
    let known: HashSet<&str> = used.iter().map(|entry| entry.file.as_str()).collect();
    let mut seen = HashSet::new();
    let total = rows.len();
    let found: Vec<_> = rows.into_iter()
        .filter(|row| !known.contains(row.file.as_str()) && seen.insert(row.file.clone()))
        .collect();
    diag(format!("detect index {name} rows={total} not_in_{source}={}", found.len()));
    found
}

/// The game app's own index rows (file -> SHA-1): `InPkgIndex` in the matrix folder, else the one inside the APK.
fn packaged_rows(root: &Path, loaded: &LoadedIndex, apks: &[PathBuf]) -> Option<(HashMap<String, String>, String)> {
    let table = |index: &bundle::MatrixIndex| -> HashMap<String, String> {
        index.rows().iter().map(|row| (row.file.clone(), row.sha1.clone())).collect()
    };
    if loaded.source == "InPkgIndex" {
        // The folder has only the app's own index, no downloaded `index` yet: comparing InPkgIndex with itself would call
        // every missing file "only in the app" (and MODs impossible). The game has not finished its first download, which
        // the user can fix; the APK's copy of the same index proves no more.
        diag("detect package index: only InPkgIndex in the game folder (no downloaded index yet), not compared with \
            itself; the game has not finished its data download");
        return None;
    }
    let local = root.join("InPkgIndex");
    if local.exists() {
        match bundle::read_bounded(&local).and_then(|data| bundle::read_matrix_index(&data)) {
            Ok((index, _)) => return Some((table(&index), "InPkgIndex".into())),
            Err(error) => diag(format!("detect package index InPkgIndex unreadable: {error:#}")),
        }
    }
    for apk in apks {
        for entry in PACKAGE_INDEXES {
            match apk_entry(apk, entry).and_then(|data| bundle::read_matrix_index(&data)) {
                Ok((index, _)) => {
                    diag(format!("detect package index {entry} in {} rows={}", apk.display(), index.rows().len()));
                    return Some((table(&index), format!("app:{entry}")));
                }
                Err(error) => diag(format!("detect package index {entry} in {}: {error:#}", apk.display())),
            }
        }
    }
    if apks.is_empty() { diag("detect package index: no game app path given"); }
    None
}

/// One file of an APK, read with the system's `unzip` (no shell); refused beyond MAX_PACKAGE_INDEX bytes.
fn apk_entry(apk: &Path, entry: &str) -> Result<Vec<u8>> {
    let mut child = Command::new("unzip").arg("-p").arg(apk).arg(entry)
        .stdin(Stdio::null()).stdout(Stdio::piped()).stderr(Stdio::null())
        .spawn().context("cannot run unzip")?;
    let mut data = Vec::new();
    let read = child.stdout.take().context("no unzip output")?.take(MAX_PACKAGE_INDEX + 1).read_to_end(&mut data);
    if data.len() as u64 > MAX_PACKAGE_INDEX {
        let _ = child.kill();
        let _ = child.wait();
        bail!("the index in the app is too large");
    }
    let status = child.wait()?;
    read?;
    if !status.success() || data.is_empty() {
        bail!("not readable (unzip exit {})", status.code().map_or("signal".to_owned(), |code| code.to_string()));
    }
    Ok(data)
}

/// `.uab` files in the matrix folder that no index lists and whose bundle is the Lua matrix.
fn unlisted_lua_bundles(root: &Path, entries: &[bundle::Entry], other: &[bundle::Entry], scan: &Scan) -> Vec<String> {
    let Ok(dir) = fs::read_dir(root) else { return Vec::new() };
    let listed: HashSet<&str> = entries.iter().chain(other.iter()).map(|entry| entry.file.as_str()).collect();
    let mut names = Vec::new();
    let mut opened = 0usize;
    for item in dir.flatten() {
        let name = item.file_name().to_string_lossy().into_owned();
        if !safe_name(&name) || listed.contains(name.as_str()) { continue; }
        // Leftovers of older game versions can be many: past the budget, the answer is the one without them.
        if scan.over() {
            diag(format!("detect unlisted files: stopped at the scan budget after {opened}"));
            break;
        }
        opened += 1;
        if bundle::bundle_name(&item.path()).ok().flatten().as_deref() == Some(LOGICAL) { names.push(name); }
        if names.len() >= 3 { break; }
    }
    names
}

const PRESERVED: &str = ".ascnet-rollback.ascnet-preserved.";

/// The copies an install killed at its very end kept (`<file>.ascnet-rollback.ascnet-preserved.<n>`, numbered from 0
/// by the device script); probed by name, so the ~85k-file folder is never listed.
fn preserved_copies(path: &Path) -> Vec<PathBuf> {
    let mut found = Vec::new();
    let mut misses = 0;
    for number in 0..1000 {
        let copy = PathBuf::from(format!("{}{PRESERVED}{number}", path.display()));
        if fs::symlink_metadata(&copy).is_ok() {
            found.push(copy);
            misses = 0;
        } else {
            misses += 1;
            if misses >= 16 { break; }
        }
    }
    found
}

/// Removes the preserved copies of a bundle once the original is safe elsewhere: the game file itself or the saved
/// original matches the current index. Otherwise they stay (one of them may be the only good original). Never fails
/// for a reason the caller could act on: it only frees space.
fn prune_preserved(root: &Path, name: &str) -> Result<()> {
    if !safe_name(name) { bail!("invalid bundle name"); }
    let path = root.join(name);
    let copies = preserved_copies(&path);
    if copies.is_empty() { return Ok(()); }
    let keep = |reason: String| -> Result<()> {
        diag(format!("prune kept {} preserved copies of {name}: {reason}", copies.len()));
        Ok(())
    };
    let entries = match load_index(root) {
        Ok((entries, _)) => entries,
        Err(error) => return keep(format!("the game index is unreadable: {error:#}")),
    };
    let Some(entry) = entries.iter().find(|entry| entry.file == name) else {
        return keep("the game index does not list the bundle".into());
    };
    let (backup, _) = backup_paths(&path);
    let original = if bundle::matches_entry(&path, entry).unwrap_or(false) {
        "the game file itself"
    } else if bundle::matches_entry(&backup, entry).unwrap_or(false) {
        "the saved original"
    } else {
        return keep("no other copy matches the game index".into());
    };
    let (mut removed, mut freed) = (0usize, 0u64);
    for copy in &copies {
        let label = copy.file_name().map_or_else(String::new, |name| name.to_string_lossy().into_owned());
        match fs::symlink_metadata(copy) {
            Ok(meta) if meta.is_file() || meta.file_type().is_symlink() => match fs::remove_file(copy) {
                Ok(()) => {
                    let size = if meta.is_file() { meta.len() } else { 0 };
                    removed += 1;
                    freed += size;
                    diag(format!("prune removed {label} ({size} bytes)"));
                }
                Err(error) => diag(format!("prune could not remove {label}: {error}")),
            },
            Ok(_) => diag(format!("prune kept {label}: not a regular file")),
            Err(error) => diag(format!("prune kept {label}: {error}")),
        }
    }
    diag(format!("prune removed {removed} of {} preserved copies of {name} ({freed} bytes); the original is {original}", copies.len()));
    Ok(())
}

fn write_cache(cache: &Path, path: &Path, index_hash: &str, state: &str) -> Result<()> {
    let name = path.file_name().context("bundle name missing")?.to_string_lossy();
    let hash = fingerprint(&bundle::read_bounded(path).with_context(|| format!("hash {}", path.display()))?);
    if let Some(parent) = cache.parent() { fs::create_dir_all(parent)?; }
    fs::write(cache, format!("{name}\n{index_hash}\n{state}\n{hash}\n")).with_context(|| format!("write cache {}", cache.display()))
}


#[cfg(any(target_os = "android", target_os = "linux"))]
fn publish_new(source: &Path, destination: &Path) -> std::io::Result<()> {
    use std::{ffi::CString, os::unix::ffi::OsStrExt};
    let source = CString::new(source.as_os_str().as_bytes())?;
    let destination = CString::new(destination.as_os_str().as_bytes())?;
    if unsafe {
        libc::syscall(libc::SYS_renameat2, libc::AT_FDCWD, source.as_ptr(),
                      libc::AT_FDCWD, destination.as_ptr(), libc::RENAME_NOREPLACE)
    } == 0 {
        Ok(())
    } else {
        Err(std::io::Error::last_os_error())
    }
}

#[cfg(not(any(target_os = "android", target_os = "linux")))]
fn publish_new(source: &Path, destination: &Path) -> std::io::Result<()> {
    fs::hard_link(source, destination)
}

fn publish_missing(source: &Path, destination: &Path, entry: &bundle::Entry) -> Result<()> {
    let root = destination.parent().context("destination has no parent")?;
    let temp = root.join(format!(".cradle-repair-{}.tmp", uuid::Uuid::new_v4()));
    let mut input = fs::File::open(source)?;
    let mut output = fs::OpenOptions::new().write(true).create_new(true).open(&temp)?;
    let result = (|| -> Result<()> {
        std::io::copy(&mut input, &mut output)?;
        output.sync_all()?;
        drop(output);
        if !bundle::matches_entry(&temp, entry)? { bail!("repair copy failed verification"); }
        match publish_new(&temp, destination) {
            Ok(()) => println!("restored"),
            Err(error) if error.kind() == ErrorKind::AlreadyExists => {}
            Err(error) => return Err(error).context("publish repair without overwriting"),
        }
        Ok(())
    })();
    if temp.exists() { fs::remove_file(temp)?; }
    result
}

/// An installed app's APK as `pm path` prints it: an absolute path to a `.apk` with no `..` and no unusual characters.
fn apk_path(path: &Path) -> bool {
    let Some(text) = path.to_str() else { return false };
    text.starts_with('/') && text.ends_with(".apk") && text.len() <= 512 && !text.split('/').any(|part| part == "..")
        && text.bytes().all(|b| b.is_ascii_alphanumeric() || b"/._-~=+".contains(&b))
}

/// The most game app files read for the packaged index (a base APK, config splits and asset packs).
const MAX_APKS: usize = 64;

/// The game app files `pm path` gave that may be read: only safe paths (apk_path), at most MAX_APKS. They only help to
/// explain a missing Lua bundle, so an unusual one, or one too many, is left out with a note and never fails detection.
fn game_apks(paths: impl IntoIterator<Item = PathBuf>) -> Vec<PathBuf> {
    let (mut kept, mut unusual, mut extra) = (Vec::new(), 0usize, 0usize);
    for path in paths {
        if !apk_path(&path) {
            unusual += 1;
        } else if kept.len() >= MAX_APKS {
            extra += 1;
        } else {
            kept.push(path);
        }
    }
    if unusual + extra > 0 {
        diag(format!("detect game app files: {} used, {unusual} with an unusual path and {extra} beyond {MAX_APKS} left out", kept.len()));
    }
    kept
}

fn run() -> Result<()> {
    let mut args = env::args_os().skip(1);
    let first = args.next().context("usage: ascnet-moddetect <matrix-dir> [cache-file] [game-apk...] | --verify <bundle>")?;
    if first == "--prepare-backup" || first == "--stage-original" || first == "--restore-backup" {
        let root = args.next().map(PathBuf::from).context("missing matrix directory")?;
        let name = args.next().context("missing bundle name")?.into_string().map_err(|_| anyhow::anyhow!("invalid bundle name"))?;
        let destination = args.next().map(PathBuf::from);
        if args.next().is_some() || (first == "--stage-original") != destination.is_some() { bail!("invalid backup arguments"); }
        return backup_action(&root, &name, first.to_str().context("invalid action")?, destination.as_deref());
    }
    if first == "--prune-preserved" {
        let root = args.next().map(PathBuf::from).context("missing matrix directory")?;
        let name = args.next().context("missing bundle name")?.into_string().map_err(|_| anyhow::anyhow!("invalid bundle name"))?;
        if args.next().is_some() { bail!("too many arguments"); }
        return prune_preserved(&root, &name);
    }
    if first == "--publish-missing" {
        let source = args.next().map(PathBuf::from).context("missing repair source")?;
        let destination = args.next().map(PathBuf::from).context("missing repair destination")?;
        let size = args.next().context("missing size")?.to_string_lossy().parse()?;
        let sha1 = args.next().context("missing SHA-1")?.to_string_lossy().into_owned();
        if args.next().is_some() || sha1.len() != 40 || !sha1.bytes().all(|b| b.is_ascii_hexdigit()) {
            bail!("invalid repair arguments");
        }
        let entry = bundle::Entry { file: String::new(), sha1, size, svn: 0, flag: 0 };
        return publish_missing(&source, &destination, &entry);
    }
    if first == "--audit-matrix" {
        let index = args.next().map(PathBuf::from).context("missing matrix index")?;
        let packaged = args.next().map(PathBuf::from).context("missing packaged index")?;
        let root = args.next().map(PathBuf::from).context("missing matrix directory")?;
        let mode = args.next().context("missing audit mode")?;
        let progress = args.next().map(PathBuf::from);
        if args.next().is_some() || (mode != "full" && mode != "missing") {
            bail!("invalid matrix audit arguments");
        }
        return bundle::audit_matrix(&index, &packaged, &root, mode == "full", progress.as_deref());
    }
    if first == "--index-rows" {
        let path = args.next().map(PathBuf::from).context("missing index path")?;
        if args.next().is_some() { bail!("too many arguments"); }
        for row in bundle::index_table(&bundle::read_bounded(&path)?)? {
            if row.file.is_empty() || !row.file.bytes().all(|b| b.is_ascii_alphanumeric() || b"._-".contains(&b))
                || row.file == "." || row.file == ".." || row.sha1.len() != 40
                || !row.sha1.bytes().all(|b| b.is_ascii_hexdigit())
            {
                bail!("invalid client resource index row");
            }
            println!("{}\t{}\t{}\t{}\t{}", row.file, row.sha1, row.size, row.svn, row.flag);
        }
        return Ok(());
    }
    if first == "--verify" {
        let path = args.next().map(PathBuf::from).context("missing bundle path")?;
        if args.next().is_some() { bail!("too many arguments"); }
        return verify(&path);
    }
    if first == "--record" {
        let root = args.next().map(PathBuf::from).context("missing matrix directory")?;
        let cache = args.next().map(PathBuf::from).context("missing cache path")?;
        let name = args.next().context("missing bundle name")?.into_string().map_err(|_| anyhow::anyhow!("invalid bundle name"))?;
        if args.next().is_some() || !safe_name(&name) { bail!("invalid record arguments"); }
        let (entries, index_hash) = load_index(&root)?;
        let entry = entries.iter().find(|entry| entry.file == name).context("bundle absent from index")?;
        let path = root.join(name);
        verify(&path)?;
        return write_cache(&cache, &path, &index_hash, state(&path, entry)?);
    }
    let root = PathBuf::from(first);
    let cache = args.next().map(PathBuf::from);
    // The game app's own files (`pm path`): only read, for its packaged index, when no Lua bundle is in the folder.
    let apks = game_apks(args.map(PathBuf::from));
    let path = detect(&root, cache.as_deref(), &apks, scan_budget())?;
    println!("{}", path.file_name().context("bundle name missing")?.to_string_lossy());
    Ok(())
}

fn main() {
    if let Err(error) = run() { eprintln!("moddetect: {error:#}"); std::process::exit(1); }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[cfg(unix)]
    #[test]
    fn atomic_copy_preserves_source_permissions() -> Result<()> {
        use std::os::unix::fs::PermissionsExt;
        let dir = std::env::temp_dir().join(format!("ascnet-mode-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let source = dir.join("source");
        let destination = dir.join("destination");
        let original = b"original";
        let entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(original), size: original.len() as u64, svn: 0, flag: 0 };
        fs::write(&source, original)?;
        fs::set_permissions(&source, fs::Permissions::from_mode(0o640))?;
        fs::write(&destination, b"previous")?;
        fs::set_permissions(&destination, fs::Permissions::from_mode(0o600))?;
        atomic_copy_verified(&source, &destination, &entry)?;
        assert_eq!(fs::metadata(&destination)?.permissions().mode() & 0o777, 0o640);
        assert_eq!(fs::read(&destination)?, original);
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn staged_copy_is_verified_before_replacing_previous_output() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-copy-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let source = dir.join("source");
        let destination = dir.join("staged");
        let original = b"original";
        let entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(original), size: original.len() as u64, svn: 0, flag: 0 };
        fs::write(&source, b"corrupt")?;
        fs::write(&destination, b"previous")?;
        assert!(atomic_copy_verified(&source, &destination, &entry).is_err());
        assert_eq!(fs::read(&destination)?, b"previous");
        assert_eq!(fs::read_dir(&dir)?.count(), 2);
        fs::write(&source, original)?;
        atomic_copy_verified(&source, &destination, &entry)?;
        assert_eq!(fs::read(&destination)?, original);
        assert_eq!(fs::read_dir(&dir)?.count(), 2);
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn restore_validates_backup_and_is_retryable() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-restore-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let path = dir.join("0123456789abcdef.uab");
        let original = b"original";
        let entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(original), size: original.len() as u64, svn: 0, flag: 0 };
        fs::write(&path, original)?;
        prepare_backup(&path, &entry, "index")?;
        fs::write(&path, b"modified")?;
        restore_backup(&path, &entry, "different-index")?;
        assert_eq!(fs::read(&path)?, original);
        restore_backup(&path, &entry, "index")?;
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn rejects_stale_or_corrupted_backups() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-backup-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let path = dir.join("0123456789abcdef.uab");
        let old = b"old original";
        let new = b"new original";
        let old_entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(old), size: old.len() as u64, svn: 1, flag: 0 };
        let new_entry = bundle::Entry { file: old_entry.file.clone(), sha1: fingerprint(new), size: new.len() as u64, svn: 2, flag: 0 };
        fs::write(&path, old)?;
        prepare_backup(&path, &old_entry, "old-index")?;
        fs::write(&path, new)?;
        assert!(check_backup(&path, &new_entry, "new-index").is_err());
        prepare_backup(&path, &new_entry, "new-index")?;
        fs::write(&path, b"modified")?;
        assert!(check_backup(&path, &new_entry, "new-index").is_ok());
        assert!(check_backup(&path, &new_entry, "other-index").is_ok());
        assert_eq!(fs::read_to_string(backup_paths(&path).1)?, backup_metadata("other-index", &new_entry));
        fs::write(backup_paths(&path).0, b"corrupt")?;
        assert!(check_backup(&path, &new_entry, "new-index").is_err());
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn migrates_only_a_legacy_backup_that_matches_the_index() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-legacy-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let path = dir.join("0123456789abcdef.uab");
        let original = b"original";
        let entry = bundle::Entry {
            file: "0123456789abcdef.uab".into(), sha1: fingerprint(original),
            size: original.len() as u64, svn: 0, flag: 0,
        };
        let (backup, metadata) = backup_paths(&path);
        fs::write(&path, b"modified")?;
        fs::write(&backup, b"bad")?;
        assert!(prepare_backup(&path, &entry, "index").is_err());
        assert!(!metadata.exists());
        fs::write(&backup, original)?;
        prepare_backup(&path, &entry, "index")?;
        assert_eq!(fs::read_to_string(&metadata)?, backup_metadata("index", &entry));
        assert!(check_backup(&path, &entry, "different").is_ok());
        assert_eq!(fs::read_to_string(&metadata)?, backup_metadata("different", &entry));
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn rejects_changed_entry_or_malformed_metadata_after_index_change() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-entry-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let path = dir.join("0123456789abcdef.uab");
        let original = b"original";
        let entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(original), size: original.len() as u64, svn: 1, flag: 0 };
        fs::write(&path, original)?;
        prepare_backup(&path, &entry, "old-index")?;
        fs::write(&path, b"modified")?;
        let (_, metadata) = backup_paths(&path);
        let before = fs::read(&metadata)?;
        for changed in [
            bundle::Entry { file: "fedcba9876543210.uab".into(), sha1: entry.sha1.clone(), size: entry.size, svn: entry.svn, flag: 0 },
            bundle::Entry { file: entry.file.clone(), sha1: entry.sha1.clone(), size: entry.size, svn: entry.svn + 1, flag: 0 },
            bundle::Entry { file: entry.file.clone(), sha1: entry.sha1.clone(), size: entry.size + 1, svn: entry.svn, flag: 0 },
            bundle::Entry { file: entry.file.clone(), sha1: fingerprint(b"different"), size: entry.size, svn: entry.svn, flag: 0 },
        ] {
            assert!(check_backup(&path, &changed, "new-index").is_err());
            assert_eq!(fs::read(&metadata)?, before);
            assert_eq!(fs::read(&path)?, b"modified");
        }
        fs::write(&metadata, format!("\n{}\n{}\n{}\n{}\n", entry.file, entry.sha1, entry.size, entry.svn))?;
        assert!(check_backup(&path, &entry, "new-index").is_err());
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn validates_original_and_modified_against_index() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("ascnet-detect-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let path = dir.join("0123456789abcdef.uab");
        let original = b"original";
        let entry = bundle::Entry { file: "0123456789abcdef.uab".into(), sha1: fingerprint(original), size: original.len() as u64, svn: 0, flag: 0 };
        fs::write(&path, original)?;
        assert_eq!(state(&path, &entry)?, "original");
        fs::write(&path, b"modified")?;
        assert!(state(&path, &entry).is_err());
        fs::write(format!("{}.ascnet-backup", path.display()), original)?;
        assert_eq!(state(&path, &entry)?, "modified");
        fs::write(format!("{}.ascnet-backup", path.display()), b"wrong")?;
        assert!(state(&path, &entry).is_err());
        fs::remove_dir_all(dir)?;
        Ok(())
    }

    #[test]
    fn rejects_invalid_names_without_panicking() {
        assert!(safe_name("0123456789abcdef.uab"));
        assert!(!safe_name("../../invalid.uab"));
        assert!(!safe_name("ああああああ.uab"));
    }

    #[test]
    fn accepts_the_real_name_forms_only() {
        assert!(safe_name("0123456789abcdef.uab")); // 4.9: 16 hex
        assert!(safe_name("0123456789abcdef0123456789abcdef01234567.uab")); // 4.8: sha1
        for name in ["0123456789ABCDEF.uab", "0123456789abcde.uab", "0123456789abcdef0.uab", "0123456789abcdef.ab",
                     "0123456789abcdef.uab.ascnet-backup", "/0123456789abcdef.uab", "../123456789abcdef.uab", ".uab", "",
                     "0123456789abcdeg.uab", "0123456789abcdef/.uab"] {
            assert!(!safe_name(name), "{name}");
        }
    }

    #[test]
    fn game_app_paths_are_validated() {
        assert!(apk_path(Path::new("/data/app/~~Ab1_-=/com.kurogame.punishing.grayraven.jp-Xy==/base.apk")));
        assert!(apk_path(Path::new("/data/app/x/split_config.arm64_v8a.apk")));
        for path in ["base.apk", "/data/app/../base.apk", "/data/app/x/base.zip", "/data/app/x y/base.apk", "/data/app/x;rm/base.apk"] {
            assert!(!apk_path(Path::new(path)), "{path}");
        }
    }

    #[test]
    fn unusual_or_surplus_game_app_paths_are_left_out_not_fatal() {
        let good = |n: usize| PathBuf::from(format!("/data/app/x/split_{n}.apk"));
        let given = vec![good(0), PathBuf::from("/data/app/x y/base.apk"), PathBuf::from("relative.apk"), good(1)];
        assert_eq!(game_apks(given), vec![good(0), good(1)]);
        let many: Vec<_> = (0..MAX_APKS + 5).map(good).collect();
        assert_eq!(game_apks(many.clone()), many[..MAX_APKS].to_vec());
        assert!(game_apks(Vec::new()).is_empty());
    }

    use bundle::fixtures::{index48, index49, lua, lua48, other, sha1_hex};

    const LUA: &str = "0123456789abcdef.uab";
    const OTHER: &str = "fedcba9876543210.uab";
    const OLD: &str = "00112233445566ff.uab";
    const LUA48: &str = "0123456789abcdef0123456789abcdef01234567.uab";

    struct Game(PathBuf);
    impl Game {
        fn new() -> Self {
            let dir = std::env::temp_dir().join(format!("cradle-detect-{}", uuid::Uuid::new_v4()));
            fs::create_dir(&dir).unwrap();
            Game(dir)
        }
        fn write(&self, name: &str, data: &[u8]) -> PathBuf {
            let path = self.0.join(name);
            fs::write(&path, data).unwrap();
            path
        }
        fn detect(&self) -> Result<String> {
            self.detect_with(&[])
        }
        fn detect_with(&self, apks: &[PathBuf]) -> Result<String> {
            let path = detect(&self.0, Some(&self.0.join("cache.txt")), apks, None)?;
            Ok(path.file_name().unwrap().to_string_lossy().into_owned())
        }
    }
    impl Drop for Game {
        fn drop(&mut self) { let _ = fs::remove_dir_all(&self.0); }
    }

    fn row<'a>(file: &'a str, data: &[u8]) -> (&'a str, String, u64, u64) {
        (file, sha1_hex(data), data.len() as u64, 0)
    }

    fn error_text(result: Result<String>) -> String {
        format!("{:#}", result.expect_err("detection should fail"))
    }

    #[test]
    fn finds_the_49_lua_bundle_and_reuses_the_cache() -> Result<()> {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write(LUA, &lua);
        game.write(OTHER, &other);
        assert_eq!(game.detect()?, LUA);
        let cache = fs::read_to_string(game.0.join("cache.txt"))?;
        assert!(cache.starts_with(&format!("{LUA}\n")) && cache.contains("\noriginal\n"));
        // A cache hit needs no scan: even with the other bundle gone the recorded file is used.
        fs::remove_file(game.0.join(OTHER))?;
        assert_eq!(game.detect()?, LUA);
        Ok(())
    }

    #[test]
    fn cache_accepts_a_verified_modified_bundle() -> Result<()> {
        let game = Game::new();
        let original = lua(1);
        game.write("index", &index49(&[row(LUA, &original)], None));
        let path = game.write(LUA, &original);
        assert_eq!(game.detect()?, LUA);
        let (backup, _) = backup_paths(&path);
        fs::write(&backup, &original)?;
        fs::write(&path, lua(9))?;
        write_cache(&game.0.join("cache.txt"), &path, &load_index(&game.0)?.1, "modified")?;
        assert_eq!(game.detect()?, LUA);
        Ok(())
    }

    #[test]
    fn finds_the_48_lua_bundle_through_the_logical_index() -> Result<()> {
        let game = Game::new();
        let lua = lua48(1);
        game.write("index", &index48(LUA48, &lua));
        game.write(LUA48, &lua);
        assert_eq!(game.detect()?, LUA48);
        // The backup actions use the same row.
        backup_action(&game.0, LUA48, "--prepare-backup", None)?;
        assert!(backup_paths(&game.0.join(LUA48)).0.exists());
        Ok(())
    }

    #[test]
    fn a_48_lua_bundle_only_in_the_app_is_reported_as_such() {
        let game = Game::new();
        let lua = lua48(1);
        game.write("index", &index48(LUA48, &lua));
        let text = error_text(game.detect());
        assert!(text.contains("is not there yet") && text.contains(FINISH_DOWNLOAD), "{text}");
        game.write("InPkgIndex", &index48(LUA48, &lua));
        let text = error_text(game.detect());
        assert!(text.contains(IN_PACKAGE) && !text.contains("finish its data download"), "{text}");
    }

    #[test]
    fn a_49_lua_bundle_only_in_the_app_is_not_called_an_unfinished_download() {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write(OTHER, &other);
        // Without the app's own index nothing tells the two causes apart.
        let text = error_text(game.detect());
        assert!(text.contains("still to download, or inside the game app") && text.contains(FINISH_DOWNLOAD), "{text}");
        // The app holds this very file: the Lua bundle is only inside the app.
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        let text = error_text(game.detect());
        assert!(text.contains(IN_PACKAGE) && !text.contains("found 0") && !text.contains("finish its data download"), "{text}");
        assert!(!game.0.join("cache.txt").exists());
    }

    #[test]
    fn a_patched_lua_bundle_that_is_not_downloaded_yet_asks_to_finish_the_download() {
        let game = Game::new();
        let (lua, shipped, other) = (lua(1), lua(5), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write("InPkgIndex", &index49(&[row(LUA, &shipped), row(OTHER, &other)], None));
        game.write(OTHER, &other);
        let text = error_text(game.detect());
        assert!(text.contains("1 needed game files are not in it: still to download)") && text.contains(FINISH_DOWNLOAD), "{text}");
        // A file the app never holds (flag 1) has to be downloaded even when the app lists the same SHA-1.
        let flagged = (LUA, sha1_hex(&lua), lua.len() as u64, 1);
        game.write("index", &index49(&[flagged, row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        let text = error_text(game.detect());
        assert!(text.contains("still to download") && !text.contains(IN_PACKAGE), "{text}");
    }

    #[test]
    fn only_the_apps_own_index_means_the_download_is_not_finished() {
        // 4.9: the folder has InPkgIndex but the game has not downloaded `index` yet. InPkgIndex compared with itself
        // would say every missing file is only in the app; the honest next step is finishing the download.
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        game.write(OTHER, &other);
        let text = error_text(game.detect());
        assert!(text.contains("no Lua bundle in the game folder") && text.contains(FINISH_DOWNLOAD), "{text}");
        assert!(text.contains("has not downloaded its file index yet") && !text.contains(IN_PACKAGE), "{text}");
        // Nothing in the folder at all but InPkgIndex.
        let game = Game::new();
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        let text = error_text(game.detect());
        assert!(text.contains(FINISH_DOWNLOAD) && !text.contains(IN_PACKAGE), "{text}");
        // 4.8 form: the logical index names the file, and it is not there.
        let game = Game::new();
        game.write("InPkgIndex", &index48(LUA48, &lua48(1)));
        let text = error_text(game.detect());
        assert!(text.contains("is not there yet") && text.contains(FINISH_DOWNLOAD) && !text.contains(IN_PACKAGE), "{text}");
    }

    #[test]
    fn reads_the_packaged_index_from_the_game_app() -> Result<()> {
        let tools = Command::new("unzip").arg("-v").output().is_ok_and(|out| out.status.success())
            && Command::new("python3").arg("-V").output().is_ok_and(|out| out.status.success());
        if !tools { eprintln!("unzip or python3 missing; skipped"); return Ok(()); }
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write(OTHER, &other);
        let packaged = game.write("packaged", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        let apk = game.0.join("base.apk");
        let status = Command::new("python3").arg("-c")
            .arg("import sys, zipfile; zipfile.ZipFile(sys.argv[1], 'w').write(sys.argv[2], 'assets/resource/matrix/InPkgIndex')")
            .arg(&apk).arg(&packaged).status()?;
        assert!(status.success());
        fs::remove_file(&packaged)?;
        let text = error_text(game.detect_with(&[game.0.join("missing.apk"), apk]));
        assert!(text.contains(IN_PACKAGE), "{text}");
        Ok(())
    }

    #[test]
    fn a_stale_leftover_listed_only_in_the_other_index_is_ignored() -> Result<()> {
        let game = Game::new();
        let (current, stale) = (lua(1), lua(2));
        game.write("index", &index49(&[row(LUA, &current)], None));
        game.write("InPkgIndex", &index49(&[row(OLD, &stale)], None));
        game.write(LUA, &current);
        game.write(OLD, &stale);
        assert_eq!(game.detect()?, LUA);
        Ok(())
    }

    #[test]
    fn two_current_lua_bundles_are_ambiguous() {
        let game = Game::new();
        let (first, second) = (lua(1), lua(2));
        game.write("index", &index49(&[row(LUA, &first), row(OLD, &second)], None));
        game.write(LUA, &first);
        game.write(OLD, &second);
        let text = error_text(game.detect());
        assert!(text.contains(AMBIGUOUS) && text.contains(LUA) && text.contains(OLD), "{text}");
    }

    #[test]
    fn a_changed_lua_bundle_without_a_saved_original_is_a_mismatch() {
        let game = Game::new();
        game.write("index", &index49(&[row(LUA, &lua(1))], None));
        game.write(LUA, &lua(2));
        let text = error_text(game.detect());
        assert!(text.contains(MISMATCH) && !text.contains("finish its data download"), "{text}");
    }

    #[test]
    fn unusual_rows_do_not_stop_detection() -> Result<()> {
        let game = Game::new();
        let lua = lua(1);
        game.write("index", &index49(&[("../0123456789abcdef.uab", "ab".repeat(20), 1, 0), ("0123456789ABCDEF.uab", "ab".repeat(20), 1, 0),
                                       ("0123456789abcdef.acb", "ab".repeat(20), 1, 0), row(LUA, &lua)], None));
        game.write(LUA, &lua);
        assert_eq!(game.detect()?, LUA);
        Ok(())
    }

    #[test]
    fn an_unlisted_lua_bundle_asks_to_finish_the_update() {
        let game = Game::new();
        let other = other(2);
        game.write("index", &index49(&[row(OTHER, &other)], None));
        game.write(OTHER, &other);
        game.write(LUA, &lua(1));
        let text = error_text(game.detect());
        assert!(text.contains("not in the game index yet") && text.contains(LUA), "{text}");
    }

    #[test]
    fn an_index_still_being_written_stops_detection_instead_of_using_the_packaged_one() {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        let index = index49(&[row(LUA, &lua), row(OTHER, &other)], None);
        game.write("InPkgIndex", &index);
        game.write(LUA, &lua);
        game.write(OTHER, &other);
        for (label, damaged) in [("cut", index[..index.len() / 2].to_vec()), ("empty", Vec::new()), ("zeros", vec![0u8; index.len()])] {
            game.write("index", &damaged);
            let text = error_text(game.detect());
            assert!(text.contains("the game index index is incomplete") && text.contains(FINISH_DOWNLOAD), "{label}: {text}");
        }
        // Once the game has written it whole, detection works.
        game.write("index", &index);
        assert_eq!(game.detect().unwrap(), LUA);
    }

    #[test]
    fn an_index_of_an_unknown_format_is_named_as_such() {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", b"PK\x03\x04 a future index format");
        game.write(LUA, &lua);
        game.write(OTHER, &other);
        let text = error_text(game.detect());
        assert!(text.contains(UNKNOWN_INDEX) && text.contains("504b0304"), "{text}");
        // The game's packaged index still works, as before.
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        assert_eq!(game.detect().unwrap(), LUA);
    }

    #[test]
    fn a_scan_out_of_time_saves_its_progress_and_goes_on_next_time() -> Result<()> {
        let game = Game::new();
        // Larger files are opened first: the Lua bundle (smallest here) is the last one.
        let lua = lua(1);
        let others: Vec<_> = (0..3u8).map(other).collect();
        assert!(others.iter().all(|data| data.len() > lua.len()));
        let names = ["1111111111111111.uab", "2222222222222222.uab", "3333333333333333.uab"];
        let mut rows = vec![row(LUA, &lua)];
        rows.extend(names.iter().zip(&others).map(|(name, data)| row(name, data)));
        game.write("index", &index49(&rows, None));
        game.write(LUA, &lua);
        for (name, data) in names.iter().zip(&others) { game.write(name, data); }
        let cache = game.0.join("cache.txt");
        let progress = progress_path(&cache);
        // No time at all: each attempt still checks one file, keeps it, and asks to apply again.
        for done in 1..=3 {
            let text = format!("{:#}", detect(&game.0, Some(&cache), &[], Some(Duration::ZERO)).unwrap_err());
            assert!(text.contains(SCAN_CONTINUE) && text.contains(&format!("{done} of 4 checked")), "{text}");
            let saved = fs::read_to_string(&progress)?;
            assert_eq!(saved.lines().count(), 2 + done, "{saved}");
        }
        // The fourth attempt reaches the Lua bundle: one verified file is taken, and the progress is gone.
        let found = detect(&game.0, Some(&cache), &[], Some(Duration::ZERO))?;
        assert_eq!(found.file_name().unwrap(), LUA);
        assert!(!progress.exists());
        assert!(fs::read_to_string(&cache)?.starts_with(LUA));
        Ok(())
    }

    #[test]
    fn progress_of_another_index_is_not_used() -> Result<()> {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        game.write(LUA, &lua);
        game.write(OTHER, &other);
        let cache = game.0.join("cache.txt");
        // A progress file that claims the Lua bundle was checked, for an index the game no longer has.
        fs::write(progress_path(&cache), format!("{PROGRESS_HEADER}\n{}\n{LUA}\n", "0".repeat(40)))?;
        assert_eq!(game.detect()?, LUA);
        assert!(!progress_path(&cache).exists());
        Ok(())
    }

    #[test]
    fn empty_or_cut_files_of_the_current_index_ask_to_finish_the_download() {
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        // The game app holds the same Lua bundle: an empty file in the folder is still a download, not "only in the app".
        game.write("InPkgIndex", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        game.write(OTHER, &other);
        game.write(LUA, b"");
        let text = error_text(game.detect());
        assert!(text.contains("1 are still empty") && text.contains(FINISH_DOWNLOAD) && !text.contains(IN_PACKAGE), "{text}");
        game.write(LUA, &lua[..lua.len() / 2]);
        let text = error_text(game.detect());
        assert!(text.contains("1 game files could not be read") && text.contains(FINISH_DOWNLOAD), "{text}");
        game.write(LUA, &lua);
        assert_eq!(game.detect().unwrap(), LUA);
    }

    #[test]
    fn damaged_leftovers_listed_only_in_the_other_index_do_not_block_the_answer() {
        let game = Game::new();
        let (lua, other, stale) = (lua(1), other(2), other(3));
        // The Lua bundle is not in the folder; a cut leftover of an older version (listed only in InPkgIndex) is.
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], Some(&[LUA, OTHER])));
        game.write("InPkgIndex", &index49(&[row(OLD, &stale)], None));
        game.write(OTHER, &other);
        game.write(OLD, &stale[..stale.len() / 2]);
        let text = error_text(game.detect());
        assert!(!text.contains("could not be read") && text.contains("1 needed game files are not in it"), "{text}");
    }

    #[cfg(unix)]
    #[test]
    fn files_shizuku_may_not_open_are_named_as_such() -> Result<()> {
        use std::os::unix::fs::PermissionsExt;
        if unsafe { libc::geteuid() } == 0 { eprintln!("running as root: permissions are not enforced; skipped"); return Ok(()); }
        let game = Game::new();
        let (lua, other) = (lua(1), other(2));
        game.write("index", &index49(&[row(LUA, &lua), row(OTHER, &other)], None));
        for name in [LUA, OTHER] {
            let path = game.write(name, if name == LUA { &lua } else { &other });
            fs::set_permissions(&path, fs::Permissions::from_mode(0o000))?;
        }
        let text = error_text(game.detect());
        assert!(text.contains(NO_ACCESS) && !text.contains(FINISH_DOWNLOAD), "{text}");
        fs::set_permissions(game.0.join("index"), fs::Permissions::from_mode(0o000))?;
        let text = error_text(game.detect());
        assert!(text.contains(NO_ACCESS), "{text}");
        Ok(())
    }

    fn preserved(path: &Path, number: usize) -> PathBuf {
        PathBuf::from(format!("{}{PRESERVED}{number}", path.display()))
    }

    #[test]
    fn preserved_copies_go_once_the_original_is_safe() -> Result<()> {
        let game = Game::new();
        let original = lua(1);
        game.write("index", &index49(&[row(LUA, &original)], None));
        let path = game.write(LUA, &original);
        for number in [0, 1, 3] { fs::write(preserved(&path, number), b"an older MOD build")?; }
        prune_preserved(&game.0, LUA)?;
        for number in [0, 1, 3] { assert!(!preserved(&path, number).exists()); }
        assert_eq!(fs::read(&path)?, original);

        // Modified game file: the copies go only while the saved original matches the index.
        fs::write(&path, lua(7))?;
        fs::write(preserved(&path, 0), &original)?;
        prune_preserved(&game.0, LUA)?;
        assert!(preserved(&path, 0).exists(), "the only good original must stay");
        fs::write(backup_paths(&path).0, &original)?;
        prune_preserved(&game.0, LUA)?;
        assert!(!preserved(&path, 0).exists());
        assert_eq!(fs::read(backup_paths(&path).0)?, original);
        Ok(())
    }

    #[test]
    fn preserved_copies_stay_when_nothing_can_be_verified() -> Result<()> {
        let game = Game::new();
        let path = game.0.join(LUA);
        fs::write(&path, lua(1))?;
        fs::write(preserved(&path, 0), b"copy")?;
        prune_preserved(&game.0, LUA)?; // no index at all
        assert!(preserved(&path, 0).exists());
        game.write("index", &index49(&[row(OTHER, &other(1))], None));
        prune_preserved(&game.0, LUA)?; // the index does not list the bundle
        assert!(preserved(&path, 0).exists());
        fs::remove_file(preserved(&path, 0))?;
        fs::create_dir(preserved(&path, 0))?;
        game.write("index", &index49(&[row(LUA, &lua(1))], None));
        prune_preserved(&game.0, LUA)?; // a folder is never removed
        assert!(preserved(&path, 0).is_dir());
        assert!(prune_preserved(&game.0, "../x.uab").is_err());
        Ok(())
    }
}
