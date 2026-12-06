#!/usr/bin/env bash
# Usage: packaging/sign-release.sh v1.2.3
# Downloads the draft release built by CI, checks it, signs SHA256SUMS with your GPG key and uploads SHA256SUMS.asc.
# Set GPG_KEY to choose a signing key other than your default one.
set -euo pipefail

TAG="${1:?Usage: $0 vX.Y.Z}"
REPO="${REPO:-$(gh repo view --json nameWithOwner --jq .nameWithOwner)}"
WORK_DIR="$(mktemp -d)"
finish() {
    status=$?
    cd /
    rm -rf "${WORK_DIR}"
    if [ "${status}" -ne 0 ]; then
        echo
        echo "Signing stopped: the step above failed. Nothing more was uploaded."
    fi
    if [ -t 0 ]; then
        read -r -p "Press Enter to finish..."
    fi
}
trap finish EXIT

echo "=== Downloading ${TAG} from ${REPO} ==="
gh release download "${TAG}" --repo "${REPO}" --dir "${WORK_DIR}" --pattern "SHA256SUMS" --pattern "*.msi" --pattern "*.deb" --pattern "*.tar.gz"
cd "${WORK_DIR}"

echo "=== Checking the files match SHA256SUMS ==="
sha256sum -c SHA256SUMS

echo "=== Checking the files were built by this repository's release workflow ==="
for file in *.msi *.deb *.tar.gz; do
    gh attestation verify "${file}" --repo "${REPO}"
done

echo "=== Signing SHA256SUMS ==="
gpg ${GPG_KEY:+--local-user "${GPG_KEY}"} --clearsign --output SHA256SUMS.asc SHA256SUMS
gpg --verify SHA256SUMS.asc

gh release upload "${TAG}" SHA256SUMS.asc --repo "${REPO}" --clobber

echo
echo "SHA256SUMS.asc uploaded. Review the draft, then publish it:"
echo "  gh release edit ${TAG} --repo ${REPO} --draft=false"
