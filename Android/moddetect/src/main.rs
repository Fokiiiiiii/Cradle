use anyhow::{bail, Context, Result};
use sha1::{Digest, Sha1};
use std::{env, fs, io::ErrorKind, path::{Path, PathBuf}};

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

fn load_index(root: &Path) -> Result<(Vec<bundle::Entry>, String)> {
    let mut errors = Vec::new();
    for name in ["index", "InPkgIndex"] {
        let path = root.join(name);
        if !path.exists() { continue; }
        match bundle::read_bounded(&path).and_then(|data| {
            let entries = bundle::index_table(&data)?;
            Ok((entries, fingerprint(&data)))
        }) {
            Ok(index) => return Ok(index),
            Err(error) => errors.push(format!("{}: {error:#}", path.display())),
        }
    }
    bail!("no readable matrix index: {}", if errors.is_empty() { "index and InPkgIndex missing".into() } else { errors.join("; ") })
}

fn safe_name(name: &str) -> bool {
    let bytes = name.as_bytes();
    bytes.len() == 20 && &bytes[16..] == b".uab" && bytes[..16].iter().all(|c| c.is_ascii_digit() || (b'a'..=b'f').contains(c))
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

fn scan_state_is_eligible(state: &str) -> bool {
    matches!(state, "original" | "modified")
}

fn detect(root: &Path, cache: Option<&Path>) -> Result<PathBuf> {
    let root = fs::canonicalize(root).with_context(|| format!("matrix directory {}", root.display()))?;
    let (entries, index_hash) = load_index(&root)?;
    if let Some(cache) = cache {
        if let Ok(data) = fs::read_to_string(cache) {
            let fields: Vec<_> = data.lines().collect();
            if fields.len() == 4 && safe_name(fields[0]) && fields[1] == index_hash {
                if let Some(entry) = entries.iter().find(|entry| entry.file == fields[0]) {
                    let path = root.join(fields[0]);
                    let result = (|| -> Result<bool> {
                        verify(&path)?;
                        let current = state(&path, entry)?;
                        let digest = fingerprint(&bundle::read_bounded(&path)?);
                        Ok(fields[2] == current && fields[3] == digest)
                    })();
                    match result {
                        Ok(true) => { write_cache(cache, &path, &index_hash, state(&path, entry)?)?; return Ok(path); }
                        Ok(false) => eprintln!("cached bundle state changed; scanning"),
                        Err(error) => eprintln!("cached bundle rejected: {error:#}"),
                    }
                }
            }
        }
    }
    // The rows of the other index too: a file the game ships in its package (InPkgIndex) and never patched is listed
    // there only, and the game may still have copied it into the matrix folder. The index hash stays the first one's.
    let other = extra_entries(&root, &entries);
    let mut candidates = Vec::new();
    let mut listed = 0usize;
    let mut absent = 0usize;
    for entry in entries.iter().chain(other.iter()) {
        if !safe_name(&entry.file) { continue; }
        listed += 1;
        let path = root.join(&entry.file);
        match fs::metadata(&path) {
            Ok(meta) => candidates.push((meta.len(), path, entry)),
            Err(_) => absent += 1,
        }
    }
    candidates.sort_by_key(|(size, ..)| std::cmp::Reverse(*size));
    eprintln!("Scanning {} bundle candidates", candidates.len());
    eprintln!("CRADLE_DIAG detect index_rows={} other_index_rows={} listed={} on_disk={} absent={}",
        entries.len(), other.len(), listed, candidates.len(), absent);
    let mut hits = Vec::new();
    let mut errors = Vec::new();
    let mut unreadable = 0usize;
    let mut named = 0usize;
    let total = candidates.len();
    for (number, (_, path, entry)) in candidates.into_iter().enumerate() {
        if number % 1000 == 0 { eprintln!("Scanning {}/{}", number + 1, total); }
        match bundle::bundle_name(&path) {
            Ok(Some(name)) if name == LOGICAL => {
                named += 1;
                match state(&path, entry) {
                    Ok(status) if scan_state_is_eligible(status) => {
                        eprintln!("CRADLE_DIAG detect candidate {} state={status}", path.display());
                        hits.push((path, status));
                    }
                    Ok(status) => {
                        eprintln!("CRADLE_DIAG detect rejected {} state={status}", path.display());
                        errors.push(format!("unsupported bundle state {status}: {}", path.display()));
                    }
                    Err(error) => {
                        eprintln!("CRADLE_DIAG detect rejected {}: {error:#}", path.display());
                        errors.push(format!("{error:#}"));
                    }
                }
            }
            Ok(_) => {},
            Err(error) => {
                unreadable += 1;
                if errors.len() < 5 { errors.push(format!("{}: {error:#}", path.display())); }
            }
        }
    }
    eprintln!("CRADLE_DIAG detect lua_named={named} eligible={} unreadable={unreadable}", hits.len());
    if hits.is_empty() && named == 0 {
        // Not in either index: a bundle the game downloaded but has not listed yet (an update still running).
        for name in unlisted_lua_bundles(&root, &entries, &other) {
            eprintln!("CRADLE_DIAG detect unlisted {name}");
            errors.push(format!("the Lua bundle {name} is not in the game index yet; open the game, finish its data download, then try again"));
        }
        if errors.is_empty() {
            errors.push("no Lua bundle in the game folder; open the game once, finish its data download, then try again".into());
        }
    }
    if hits.len() != 1 {
        bail!("expected one valid Lua Matrix bundle, found {} (listed {listed}, on disk {total}, Lua {named}, unreadable {unreadable}); errors: {}",
            hits.len(), errors.join("; "));
    }
    let (path, state) = hits.remove(0);
    if let Some(cache) = cache { write_cache(cache, &path, &index_hash, state)?; }
    Ok(path)
}

/// Rows of the index that load_index did not use, minus files it already lists.
fn extra_entries(root: &Path, used: &[bundle::Entry]) -> Vec<bundle::Entry> {
    let mut found = Vec::new();
    let mut tables = 0;
    for name in ["index", "InPkgIndex"] {
        let path = root.join(name);
        let Ok(data) = bundle::read_bounded(&path) else { continue };
        let Ok(rows) = bundle::index_table(&data) else {
            eprintln!("CRADLE_DIAG detect index {name} unreadable");
            continue;
        };
        tables += 1;
        eprintln!("CRADLE_DIAG detect index {name} rows={}", rows.len());
        if tables == 1 { continue; }
        for row in rows {
            if !used.iter().any(|entry| entry.file == row.file) && !found.iter().any(|entry: &bundle::Entry| entry.file == row.file) {
                found.push(row);
            }
        }
    }
    found
}

/// `.uab` files in the matrix folder that no index lists and whose bundle is the Lua matrix.
fn unlisted_lua_bundles(root: &Path, entries: &[bundle::Entry], other: &[bundle::Entry]) -> Vec<String> {
    let Ok(dir) = fs::read_dir(root) else { return Vec::new() };
    let mut names = Vec::new();
    for item in dir.flatten() {
        let name = item.file_name().to_string_lossy().into_owned();
        if !name.ends_with(".uab") || !safe_name(&name) { continue; }
        if entries.iter().chain(other.iter()).any(|entry| entry.file == name) { continue; }
        if bundle::bundle_name(&item.path()).ok().flatten().as_deref() == Some(LOGICAL) { names.push(name); }
        if names.len() >= 3 { break; }
    }
    names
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

fn run() -> Result<()> {
    let mut args = env::args_os().skip(1);
    let first = args.next().context("usage: ascnet-moddetect <matrix-dir> [cache-file] | --verify <bundle>")?;
    if first == "--prepare-backup" || first == "--stage-original" || first == "--restore-backup" {
        let root = args.next().map(PathBuf::from).context("missing matrix directory")?;
        let name = args.next().context("missing bundle name")?.into_string().map_err(|_| anyhow::anyhow!("invalid bundle name"))?;
        let destination = args.next().map(PathBuf::from);
        if args.next().is_some() || (first == "--stage-original") != destination.is_some() { bail!("invalid backup arguments"); }
        return backup_action(&root, &name, first.to_str().context("invalid action")?, destination.as_deref());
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
    if args.next().is_some() { bail!("too many arguments"); }
    let path = detect(&root, cache.as_deref())?;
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
    fn accepts_verified_modified_bundle_during_cache_recovery() {
        assert!(scan_state_is_eligible("original"));
        assert!(scan_state_is_eligible("modified"));
    }
}
