# Verifying a WriteUp release

Each release contains:

- `writeup-<version>-win-x64.msi`: Windows installer
- `writeup_<version>_amd64.deb`: Debian/Ubuntu package
- `writeup-<version>-linux-x64.tar.gz`: portable Linux build
- `SHA256SUMS`: checksums of the files above
- `SHA256SUMS.asc`: the same checksums, signed with the maintainer's GPG key

## 1. Import the GPG public key

Download [GPG.txt](https://github.com/NotesOnBlockchain/WriteUp/blob/main/GPG.txt) and import it:

```sh
gpg --import GPG.txt
```

## 2. Verify the signed checksums

Put `SHA256SUMS.asc` in the same folder as the files you downloaded, then check the signature:

```sh
gpg --verify SHA256SUMS.asc
```

You should see `Good signature from ...`. Then check your downloads against the signed checksums:

```sh
sha256sum --ignore-missing -c SHA256SUMS.asc
```

Every file you downloaded should be reported as `OK`.

On Windows without `sha256sum`, compare the output of this PowerShell command with the matching line in `SHA256SUMS.asc`:

```powershell
Get-FileHash .\writeup-<version>-win-x64.msi -Algorithm SHA256
```

## 3. Verify the build provenance (optional)

Every package is built by this repository's GitHub Actions release workflow, which records where and from which commit it was built. With the [GitHub CLI](https://cli.github.com/):

```sh
gh attestation verify writeup_<version>_amd64.deb --repo NotesOnBlockchain/WriteUp
```

## 4. Verify the signed Git tag (optional)

Each release is built from a signed Git tag:

```sh
git clone https://github.com/NotesOnBlockchain/WriteUp.git
cd WriteUp
git verify-tag v<version>
```

### Notes for Windows users

The Windows installer may trigger SmartScreen warnings because it is not signed with a commercial Authenticode certificate. This does not affect the verification above.
