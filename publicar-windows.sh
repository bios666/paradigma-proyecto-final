#!/usr/bin/env bash
# Genera el ejecutable para Windows (64 bits) en publicar/windows/StockVentas.exe.
# Es un solo archivo que trae todo adentro: en la PC con Windows no hace falta instalar .NET.
# Uso: ./publicar-windows.sh   (desde la carpeta del proyecto)
set -euo pipefail
cd "$(dirname "$0")"

DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
command -v "$DOTNET" >/dev/null 2>&1 || DOTNET=dotnet
SALIDA="publicar/windows"

rm -rf "$SALIDA"
"$DOTNET" publish src/StockVentas.Escritorio/StockVentas.Escritorio.csproj \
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

echo
echo "Listo: $SALIDA/StockVentas.exe ($(du -h "$SALIDA/StockVentas.exe" | cut -f1))"
