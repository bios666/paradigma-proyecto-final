#!/usr/bin/env bash
# Genera los programas para Windows y para Linux en la carpeta publicar/.
set -euo pipefail
cd "$(dirname "$0")"
./publicar-windows.sh
./publicar-linux.sh
