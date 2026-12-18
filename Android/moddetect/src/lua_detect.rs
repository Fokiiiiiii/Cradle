// Included into `mod bundle` together with bundle.rs and matrix_audit.rs, so it may use bundle.rs's private helpers.

/// What a matrix `index` / `InPkgIndex` says about where the Lua bundle is.
pub(crate) enum MatrixIndex {
    /// 4.9: rows keyed by physical file. The Lua bundle is one of them; only the bundle itself names its asset.
    Files(Vec<Entry>),
    /// 4.8: the index maps the logical asset to its file (`<sha1>.uab`), with that file's SHA-1 and size.
    Logical(Entry),
}

impl MatrixIndex {
    pub(crate) fn format(&self) -> &'static str {
        match self { MatrixIndex::Files(_) => "4.9", MatrixIndex::Logical(_) => "4.8" }
    }

    pub(crate) fn rows(&self) -> &[Entry] {
        match self { MatrixIndex::Files(rows) => rows, MatrixIndex::Logical(entry) => std::slice::from_ref(entry) }
    }
}

/// Decodes an index file. `required`: the files of the index's mandatory download groups (4.9 document index only),
/// which a finished data download always has unless the game app itself holds them.
pub(crate) fn read_matrix_index(data: &[u8]) -> Result<(MatrixIndex, Option<HashSet<String>>)> {
    let payload = decode_index(data)?.payload;
    // The 4.8 layout first, as resolve() does: a 4.9 table never has a row keyed by the logical asset.
    if let Some(entry) = logical_entry(&payload)? {
        return Ok((MatrixIndex::Logical(entry), None));
    }
    let rows = file_table(&payload)?
        .with_context(|| format!("neither a 4.9 file table nor a 4.8 entry for {LOGICAL_ASSET} in the index"))?;
    let names: HashSet<&str> = rows.iter().map(|row| row.file.as_str()).collect();
    let required = required_matrix_names(&payload, &names).ok();
    Ok((MatrixIndex::Files(rows), required))
}

/// The 4.8 row `{LOGICAL_ASSET: [file, sha1, size]}` of a logical index, or None when the index has no such row.
fn logical_entry(payload: &[u8]) -> Result<Option<Entry>> {
    let Some(file) = matrix_name(payload)? else { return Ok(None) };
    let key = LOGICAL_ASSET.as_bytes();
    let mut encodings: Vec<Vec<u8>> = vec![[&[0xd9, key.len() as u8][..], key].concat(),
                                           [&[0xda, 0, key.len() as u8][..], key].concat()];
    if key.len() < 32 {
        encodings.push([&[0xa0 | key.len() as u8][..], key].concat());
    }
    for encoded in &encodings {
        let mut from = 0;
        while let Some(found) = payload[from..].windows(encoded.len()).position(|window| window == encoded.as_slice()) {
            let start = from + found + encoded.len();
            from = from + found + 1;
            let Ok(Some(entry)) = logical_row(payload, start) else { continue };
            if entry.file == file {
                return Ok(Some(entry));
            }
        }
    }
    bail!("the 4.8 index entry for {LOGICAL_ASSET} has no SHA-1 or size")
}

/// `[file, sha1, size, ...]` at `offset`; None unless all three are present and well formed.
fn logical_row(payload: &[u8], mut offset: usize) -> Result<Option<Entry>> {
    let marker = *payload.get(offset).context("truncated 4.8 index row")?;
    offset += 1;
    let count = match marker {
        0x90..=0x9f => (marker & 15) as usize,
        0xdc => { offset += 2; be_u16(payload, offset - 2)? as usize }
        0xdd => { offset += 4; be_u32(payload, offset - 4)? as usize }
        _ => return Ok(None),
    };
    if count < 3 {
        return Ok(None);
    }
    let (Some(file), next) = mp_read_str(payload, offset)? else { return Ok(None) };
    let (Some(sha1), next) = mp_read_str(payload, next)? else { return Ok(None) };
    let (Some(size), _) = mp_read_int(payload, next)? else { return Ok(None) };
    if sha1.len() != 40 || !sha1.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Ok(None);
    }
    Ok(Some(Entry { file: file.to_owned(), sha1: sha1.to_ascii_lowercase(), size, svn: 0, flag: 0 }))
}

/// Synthetic game files for the detector's tests: real PGR-protected bundles whose AssetBundle is named as asked.
#[cfg(test)]
pub(crate) mod fixtures {
    use super::*;

    fn context() -> [u8; 32] {
        let mut context = [7u8; 32];
        for (index, value) in context[..16].iter_mut().enumerate() { *value = index as u8; }
        context
    }

    /// A seed (no NUL) whose AES-CTR decryption yields `context()`.
    fn seed() -> [u8; 32] {
        use ctr::cipher::{KeyIvInit, StreamCipher};
        let plain: [u8; 16] = [0x01, 0x23, 0x45, 0x67, 0x89, 0xab, 0xcd, 0xef, 0x77, 0x77, 0x77, 0x77, 0x77, 0x77, 0x77, 0x77];
        for k in 1..=255u8 {
            let iv = [k; 16];
            let mut sealed = plain;
            Aes128Ctr::new_from_slices(KEY, &iv).unwrap().apply_keystream(&mut sealed);
            if sealed.iter().all(|b| *b != 0) {
                let mut out = [0u8; 32];
                out[..16].copy_from_slice(&sealed);
                out[16..].copy_from_slice(&iv);
                return out;
            }
        }
        unreachable!()
    }

    fn unity_bundle(payload: &[u8], protected: bool, prefixed: bool) -> Vec<u8> {
        let context = context();
        let mut blocks = Vec::new();
        for (index, part) in payload.chunks(4096).enumerate() {
            let mut packed = lz4_flex::block::compress(part);
            if protected {
                transform_controls(&mut packed, &context, index, true).unwrap();
            }
            blocks.push((part.len(), packed));
        }
        let mut directory = vec![0u8; 16];
        directory.extend((blocks.len() as u32).to_be_bytes());
        for (plain, packed) in &blocks {
            directory.extend((*plain as u32).to_be_bytes());
            directory.extend((packed.len() as u32).to_be_bytes());
            directory.extend(3u16.to_be_bytes());
        }
        directory.extend(1u32.to_be_bytes());
        directory.extend(0u64.to_be_bytes());
        directory.extend((payload.len() as u64).to_be_bytes());
        directory.extend(4u32.to_be_bytes());
        directory.extend(b"CAB-test\0");
        let info = lz4_flex::block::compress(&directory);
        let mut body = b"UnityFS\0".to_vec();
        body.extend(6u32.to_be_bytes());
        body.extend(b"5.x.x\0");
        body.extend(b"2022.3.52f1c1\0");
        let fields = body.len();
        body.extend([0u8; 8]);
        body.extend((info.len() as u32).to_be_bytes());
        body.extend((directory.len() as u32).to_be_bytes());
        body.extend((if protected { 0x1243u32 } else { 0x243 }).to_be_bytes());
        if protected {
            body.extend([0u8; 4]);
            body.extend(seed());
            body.extend([0u8, 0u8]);
        } else {
            body.resize(align16(body.len()).unwrap(), 0);
        }
        body.extend(&info);
        body.resize(align16(body.len()).unwrap(), 0);
        for (_, packed) in &blocks {
            body.extend(packed);
        }
        let size = body.len() as u64;
        body[fields..fields + 8].copy_from_slice(&size.to_be_bytes());
        if !prefixed {
            return body;
        }
        let mut file = PREFIX_MAGIC.to_vec();
        file.resize(PREFIX_LEN, 0);
        file.extend(body);
        file
    }

    /// Serialized file v22 holding a GameObject and an AssetBundle object named `name`.
    fn serialized(name: &str, salt: u8) -> Vec<u8> {
        let mut m = vec![0u8; 48];
        m[8..12].copy_from_slice(&22u32.to_be_bytes());
        m.extend(b"2022.3.52f1c1\0");
        m.extend(19i32.to_le_bytes());
        m.push(0);
        m.extend(2u32.to_le_bytes());
        for class in [1u32, ASSET_BUNDLE_CLASS] {
            m.extend(class.to_le_bytes());
            m.push(0);
            m.extend((-1i16).to_le_bytes());
            m.extend([0xaa; 16]);
        }
        m.extend(2u32.to_le_bytes());
        for (path_id, start, type_id) in [(1i64, 0u64, 0u32), (2, 8, 1)] {
            while m.len() % 4 != 0 { m.push(0); }
            m.extend(path_id.to_le_bytes());
            m.extend(start.to_le_bytes());
            m.extend(4u32.to_le_bytes());
            m.extend(type_id.to_le_bytes());
        }
        let data_offset = align16(m.len()).unwrap();
        m.resize(data_offset, 0);
        m.extend(*b"abcd\0\0\0\0");
        m.extend((name.len() as u32).to_le_bytes());
        m.extend(name.as_bytes());
        m.resize(align4(m.len()).unwrap() + 4, 0);
        m[32..40].copy_from_slice(&(data_offset as u64).to_be_bytes());
        m.push(salt);
        m
    }

    /// A 4.9 game bundle (prefixed, protected) whose AssetBundle is the Lua matrix; `salt` makes its bytes unique.
    pub(crate) fn lua(salt: u8) -> Vec<u8> {
        unity_bundle(&serialized(LOGICAL_ASSET, salt), true, true)
    }

    /// A 4.9 game bundle that holds something else.
    pub(crate) fn other(salt: u8) -> Vec<u8> {
        unity_bundle(&serialized("assets/product/ui/other.prefab.ab", salt), true, true)
    }

    /// A 4.8 game bundle (protected, no prefix) holding the Lua matrix.
    pub(crate) fn lua48(salt: u8) -> Vec<u8> {
        unity_bundle(&serialized(LOGICAL_ASSET, salt), true, false)
    }

    pub(crate) fn sha1_hex(data: &[u8]) -> String {
        format!("{:x}", Sha1::digest(data))
    }

    fn str8(s: &str) -> Vec<u8> {
        let mut v = vec![0xd9, s.len() as u8];
        v.extend(s.as_bytes());
        v
    }

    /// A 4.9 index file: rows (file, sha1, size, flag), plus mandatory download groups when `required` is given.
    pub(crate) fn index49(rows: &[(&str, String, u64, u64)], required: Option<&[&str]>) -> Vec<u8> {
        let mut v = vec![0x96, 0xdf];
        v.extend((rows.len() as u32).to_be_bytes());
        for (file, sha1, size, flag) in rows {
            v.extend(str8(file));
            v.extend([0x96, 0xa0]);
            v.extend(str8(sha1));
            v.push(0xce);
            v.extend((*size as u32).to_be_bytes());
            v.push(0xce);
            v.extend(1_739_029u32.to_be_bytes());
            v.extend([0x90, *flag as u8]);
        }
        match required {
            Some(names) => {
                v.extend([0x80, 0xc0]);
                v.push(0xdc);
                v.extend((names.len() as u16).to_be_bytes());
                for name in names { v.extend(str8(name)); }
                v.extend([0x90, 0xc0]);
            }
            None => v.extend([0xc0; 5]),
        }
        unity_bundle(&v, false, false)
    }

    /// A 4.8 index file (protected): `{LOGICAL_ASSET: [file, sha1, size]}`.
    pub(crate) fn index48(file: &str, data: &[u8]) -> Vec<u8> {
        let mut v = vec![0x93, 0x81];
        v.extend(str8(LOGICAL_ASSET));
        v.push(0x93);
        v.extend(str8(file));
        v.extend(str8(&sha1_hex(data)));
        v.push(0xce);
        v.extend((data.len() as u32).to_be_bytes());
        v.extend([0xc0, 0xc0]);
        unity_bundle(&v, true, false)
    }

    #[test]
    fn fixtures_are_named_as_the_detector_expects() -> Result<()> {
        let dir = std::env::temp_dir().join(format!("cradle-fixture-{}", uuid::Uuid::new_v4()));
        fs::create_dir(&dir)?;
        let result = (|| -> Result<()> {
            for (name, data, expected) in [("a", lua(1), Some(LOGICAL_ASSET)), ("b", other(1), Some("assets/product/ui/other.prefab.ab")),
                                           ("c", lua48(1), Some(LOGICAL_ASSET))] {
                fs::write(dir.join(name), &data)?;
                assert_eq!(bundle_name(&dir.join(name))?.as_deref(), expected);
            }
            Ok(())
        })();
        fs::remove_dir_all(&dir)?;
        result
    }

    #[test]
    fn reads_both_index_formats() -> Result<()> {
        let lua = lua48(3);
        let (index, required) = read_matrix_index(&index48("0123456789abcdef0123456789abcdef01234567.uab", &lua))?;
        assert!(required.is_none());
        let MatrixIndex::Logical(entry) = index else { panic!("expected a 4.8 index") };
        assert_eq!((entry.file.as_str(), entry.sha1.clone(), entry.size),
                   ("0123456789abcdef0123456789abcdef01234567.uab", sha1_hex(&lua), lua.len() as u64));

        let rows = [("0123456789abcdef.uab", "ab".repeat(20), 10, 0), ("fedcba9876543210.uab", "cd".repeat(20), 20, 1)];
        let (index, required) = read_matrix_index(&index49(&rows, Some(&["0123456789abcdef.uab"])))?;
        assert_eq!(index.format(), "4.9");
        assert_eq!(index.rows().len(), 2);
        assert_eq!(required, Some(HashSet::from(["0123456789abcdef.uab".to_owned()])));
        let (_, required) = read_matrix_index(&index49(&rows, None))?;
        assert!(required.is_none());
        Ok(())
    }

    #[test]
    fn a_48_entry_without_checksum_is_refused() {
        let mut v = vec![0x93, 0x81];
        v.extend(str8(LOGICAL_ASSET));
        v.push(0x91);
        v.extend(str8("m.uab"));
        v.extend([0xc0, 0xc0]);
        assert!(read_matrix_index(&unity_bundle(&v, true, false)).is_err());
    }
}
