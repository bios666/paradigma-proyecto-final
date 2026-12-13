#!/usr/bin/env bash
# Genera el programa para Windows (64 bits) en publicar/windows/:
#   - StockVentas.exe              un solo archivo que trae todo adentro (no hace falta instalar .NET)
#   - StockVentas-Instalador.exe   el mismo programa con instalador: lo copia a la PC con accesos directos y, así,
#                                  Windows no muestra «Windows protegió su PC» cada vez que se abre
#                                  (ver empaquetado/windows/stockventas.nsi)
# Uso: ./publicar-windows.sh   (desde la carpeta del proyecto; necesita NSIS para el instalador: sudo apt install nsis)
set -euo pipefail
cd "$(dirname "$0")"

DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
command -v "$DOTNET" >/dev/null 2>&1 || DOTNET=dotnet
PROYECTO=src/StockVentas.Escritorio/StockVentas.Escritorio.csproj
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROYECTO" | head -1)
SALIDA="publicar/windows"

rm -rf "$SALIDA"
"$DOTNET" publish "$PROYECTO" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=None -p:DebugSymbols=false \
  -o "$SALIDA"

# Los paquetes de gráficos copian sus símbolos de depuración (.pdb): no hacen falta para usar el programa.
rm -f "$SALIDA"/*.pdb
mv "$SALIDA/StockVentas.Escritorio.exe" "$SALIDA/StockVentas.exe"
cp LEEME-Windows.txt "$SALIDA/LEEME.txt"

# ---- Instalador ----
MAKENSIS="${MAKENSIS:-makensis}"
if command -v "$MAKENSIS" >/dev/null 2>&1; then
  "$MAKENSIS" -V2 -DVERSION="$VERSION" -DORIGEN="$PWD/$SALIDA" \
    -DSALIDA="$PWD/$SALIDA/StockVentas-Instalador.exe" empaquetado/windows/stockventas.nsi
fi

echo
echo "Listo: $SALIDA/StockVentas.exe ($(du -h "$SALIDA/StockVentas.exe" | cut -f1))"
if [ -f "$SALIDA/StockVentas-Instalador.exe" ]; then
  echo "       $SALIDA/StockVentas-Instalador.exe ($(du -h "$SALIDA/StockVentas-Instalador.exe" | cut -f1))"
else
  echo "Falta el instalador: para armarlo, instalá NSIS (sudo apt install nsis) y volvé a correr este script."
fi
