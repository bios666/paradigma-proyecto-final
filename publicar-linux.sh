#!/usr/bin/env bash
# Genera el programa para Linux (64 bits) en publicar/linux/:
#   - StockVentas                       un solo archivo que trae todo adentro (no hace falta instalar .NET)
#   - stockventas_<versión>_amd64.deb   el mismo programa como paquete: va a /opt/stockventas, con acceso en el
#                                       menú de aplicaciones, ícono y el comando «stockventas»
# Uso: ./publicar-linux.sh   (desde la carpeta del proyecto; necesita dpkg-deb para el .deb)
set -euo pipefail
umask 022 # carpetas del paquete con los permisos que espera Debian (755)
cd "$(dirname "$0")"

DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
command -v "$DOTNET" >/dev/null 2>&1 || DOTNET=dotnet
PROYECTO=src/StockVentas.Escritorio/StockVentas.Escritorio.csproj
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROYECTO" | head -1)
SALIDA="publicar/linux"
TEMPORAL="publicar/.armado-deb"

rm -rf "$SALIDA" "$TEMPORAL"
"$DOTNET" publish "$PROYECTO" \
  -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=None -p:DebugSymbols=false \
  -o "$SALIDA"
rm -f "$SALIDA"/*.pdb "$SALIDA"/*.dbg
mv "$SALIDA/StockVentas.Escritorio" "$SALIDA/StockVentas"
chmod 755 "$SALIDA/StockVentas"
cp LEEME-Linux.txt "$SALIDA/LEEME.txt"

# ---- Paquete .deb ----
install -Dm755 "$SALIDA/StockVentas" "$TEMPORAL/opt/stockventas/StockVentas"
mkdir -p "$TEMPORAL/usr/bin"
ln -s /opt/stockventas/StockVentas "$TEMPORAL/usr/bin/stockventas"
install -Dm644 empaquetado/linux/stockventas.desktop "$TEMPORAL/usr/share/applications/stockventas.desktop"
for tamano in 16 24 32 48 64 128 256 512; do
  install -Dm644 "empaquetado/iconos/stockventas-$tamano.png" \
    "$TEMPORAL/usr/share/icons/hicolor/${tamano}x${tamano}/apps/stockventas.png"
done
install -Dm644 LEEME-Linux.txt "$TEMPORAL/usr/share/doc/stockventas/LEEME.txt"

mkdir -p "$TEMPORAL/DEBIAN"
install -m755 empaquetado/linux/postinst empaquetado/linux/postrm "$TEMPORAL/DEBIAN/"
cat > "$TEMPORAL/DEBIAN/control" <<CONTROL
Package: stockventas
Version: $VERSION
Section: misc
Priority: optional
Architecture: amd64
Maintainer: StockVentas <stockventas@localhost>
Installed-Size: $(du -sk --exclude=DEBIAN "$TEMPORAL" | cut -f1)
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, libfontconfig1, libx11-6, libxext6, libxi6, libxrandr2, libice6, libsm6, libicu76 | libicu74 | libicu72 | libicu71 | libicu70 | libicu67
Description: Sistema de Gestión de Stock y Ventas
 Programa para comercios: productos y stock (por unidad o por kg), ventas con
 comprobante, cajas de los empleados y salidas de dinero, cuentas corrientes de
 clientes, precios y promociones, reportes y copias de seguridad.
CONTROL

DEB="$SALIDA/stockventas_${VERSION}_amd64.deb"
dpkg-deb --root-owner-group -Zxz --build "$TEMPORAL" "$DEB" >/dev/null
rm -rf "$TEMPORAL"

echo
echo "Listo:"
echo "  $SALIDA/StockVentas ($(du -h "$SALIDA/StockVentas" | cut -f1))"
echo "  $DEB ($(du -h "$DEB" | cut -f1))"
