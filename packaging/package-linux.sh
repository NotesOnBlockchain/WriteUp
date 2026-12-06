#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

APP_NAME="writeup"
PROJECT_PATH="WriteUpProject.Desktop/WriteUpProject.Desktop.csproj"
EXECUTABLE="WriteUpProject.Desktop"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)"
RUNTIME="linux-x64"
DIST_DIR="dist"
PUBLISH_DIR="${DIST_DIR}/${RUNTIME}"
PKG_DIR="${DIST_DIR}/deb_pkg"

if [ -z "${VERSION}" ]; then
    echo "Could not read <Version> from Directory.Build.props" >&2
    exit 1
fi

echo "=== Cleaning up ==="
rm -rf "${DIST_DIR}"
mkdir -p "${PUBLISH_DIR}"

echo "=== Publishing ${APP_NAME} ${VERSION} for ${RUNTIME} ==="
dotnet publish "${PROJECT_PATH}" \
    -c Release \
    -r "${RUNTIME}" \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:PublishTrimmed=false \
    -p:DebugType=none \
    -o "${PUBLISH_DIR}"

# --- TAR.GZ package ---
echo "=== Creating tar.gz package ==="
tar -czf "${DIST_DIR}/${APP_NAME}-${VERSION}-${RUNTIME}.tar.gz" \
    -C "${DIST_DIR}" \
    --transform "s,^${RUNTIME},${APP_NAME}-${VERSION}," \
    "${RUNTIME}"

# --- DEB package ---
echo "=== Creating deb package ==="
mkdir -p "${PKG_DIR}/DEBIAN" \
         "${PKG_DIR}/opt/${APP_NAME}" \
         "${PKG_DIR}/usr/bin" \
         "${PKG_DIR}/usr/share/applications" \
         "${PKG_DIR}/usr/share/pixmaps"

cp -r "${PUBLISH_DIR}/." "${PKG_DIR}/opt/${APP_NAME}/"

cat > "${PKG_DIR}/usr/bin/${APP_NAME}" <<EOF
#!/bin/sh
exec /opt/${APP_NAME}/${EXECUTABLE} "\$@"
EOF

cat > "${PKG_DIR}/usr/share/applications/${APP_NAME}.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=WriteUp
Comment=Create unsigned PSBTs with an OP_RETURN message
Exec=${APP_NAME}
Icon=${APP_NAME}
Terminal=false
Categories=Utility;
EOF

cp "WriteUpProject.Desktop/Assets/writeuplogo.png" "${PKG_DIR}/usr/share/pixmaps/${APP_NAME}.png"

# Earlier releases were packaged as "writeupproject"; Conflicts + Replaces lets dpkg remove it on upgrade.
cat > "${PKG_DIR}/DEBIAN/control" <<EOF
Package: ${APP_NAME}
Version: ${VERSION}
Section: utils
Priority: optional
Architecture: amd64
Conflicts: writeupproject
Replaces: writeupproject
Maintainer: Petho Adam <petho.adam@hotmail.com>
Description: Write unchangeable message onto the Blockchain.
 A small desktop app for creating PSBTs with custom OP_RETURN outputs.
EOF

find "${PKG_DIR}" -type d -exec chmod 755 {} +
chmod 644 "${PKG_DIR}/DEBIAN/control" "${PKG_DIR}/usr/share/applications/${APP_NAME}.desktop" "${PKG_DIR}/usr/share/pixmaps/${APP_NAME}.png"
chmod 755 "${PKG_DIR}/usr/bin/${APP_NAME}" "${PKG_DIR}/opt/${APP_NAME}/${EXECUTABLE}"

dpkg-deb --build --root-owner-group "${PKG_DIR}" "${DIST_DIR}/${APP_NAME}_${VERSION}_amd64.deb"

echo "=== Packages created ==="
ls -l "${DIST_DIR}"/*.tar.gz "${DIST_DIR}"/*.deb
