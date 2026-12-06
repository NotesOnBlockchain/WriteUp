# Releasing WriteUp

Releases are built by GitHub Actions from a signed tag. Your GPG key never leaves your machine: CI builds and drafts the release, you check and sign the checksums locally.

## One-time setup

- Install [GitHub CLI](https://cli.github.com/) and run `gh auth login`.
- Have the GPG key published in [GPG.txt](GPG.txt) on this machine, and let Git sign tags with it:

  ```sh
  git config --global user.signingkey <KEY-ID>
  ```

## Release steps

1. **Set the version.** Change `<Version>` in [Directory.Build.props](Directory.Build.props) (for example `0.2.0`), commit and push it to `main`. It is the only place the version lives; the app, the `.msi`, the `.deb` and the `.tar.gz` all read it.

2. **Tag and push.**

   ```sh
   git tag -s v0.2.0 -m "WriteUp 0.2.0"
   git push origin v0.2.0
   ```

   The [Release workflow](.github/workflows/release.yml) then:
   - refuses to continue if the tag is not `v` + `<Version>`, or is not signed by the key in `GPG.txt`,
   - runs the tests,
   - builds `writeup-<version>-win-x64.msi` on Windows and `writeup_<version>_amd64.deb` + `writeup-<version>-linux-x64.tar.gz` on Linux,
   - writes `SHA256SUMS` and records a GitHub build-provenance attestation for each package,
   - creates a **draft** GitHub release with all of the above.

3. **Check and sign.**

   ```sh
   packaging/sign-release.sh v0.2.0
   ```

   This downloads the draft, checks every file against `SHA256SUMS` and its build provenance, signs `SHA256SUMS` into `SHA256SUMS.asc` and uploads it. Set `GPG_KEY=<KEY-ID>` if the release key is not your default key.

4. **Publish.** Review the generated release notes on GitHub and publish the draft (or run the `gh release edit` command the script prints).

## Dry run

To check that packaging still works without releasing anything, open **Actions → Release → Run workflow**. It runs the tests and builds every package; the results are attached to the workflow run as artifacts.

## If a release fails

Fix the problem, then delete the draft release and the tag, and tag again:

```sh
git tag -d v0.2.0
git push --delete origin v0.2.0
```

Never reuse a tag that belonged to a published release; bump the version instead.

## Building packages locally

- Linux (`.deb` and `.tar.gz` in `dist/`): `bash packaging/package-linux.sh` (needs `dpkg-deb`).
- Windows (`.msi` in `WriteUpProject.WinInstaller/bin/Release/en-US/`): `dotnet build WriteUpProject.WinInstaller/WriteUpProject.WinInstaller.wixproj -c Release`.

Local packages are for testing only. Published releases always come from the workflow.
