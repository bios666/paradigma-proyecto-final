; Instalador de Stock y Ventas para Windows. Lo arma ./publicar-windows.sh con NSIS (sudo apt install nsis).
;
; Se instala para el usuario actual, sin pedir permisos de administrador, en %LOCALAPPDATA%\Programs\StockVentas,
; con accesos directos en el menú Inicio y en el Escritorio.
; El .exe que se descarga de Internet queda marcado como «descargado» y, como no está firmado, Windows muestra
; «Windows protegió su PC» cada vez que se abre. El programa que copia el instalador no lleva esa marca:
; Windows avisa una sola vez (al abrir el instalador) y después el programa abre sin aviso.
; Los datos están en otra carpeta (%LOCALAPPDATA%\StockVentas): instalar encima o desinstalar no los borra.
;
; Recibe (makensis -D...):
;   VERSION  versión del programa (1.1.1)
;   ORIGEN   carpeta con StockVentas.exe y LEEME.txt (publicar/windows)
;   SALIDA   ruta del instalador que se genera

!ifndef VERSION | ORIGEN | SALIDA
  !error "Faltan -DVERSION, -DORIGEN o -DSALIDA: usar ./publicar-windows.sh"
!endif

Unicode true
!include "MUI2.nsh"

!define NOMBRE "Stock y Ventas"
!define CLAVE_DESINSTALAR "Software\Microsoft\Windows\CurrentVersion\Uninstall\StockVentas"

Name "${NOMBRE}"
OutFile "${SALIDA}"
InstallDir "$LOCALAPPDATA\Programs\StockVentas"
InstallDirRegKey HKCU "${CLAVE_DESINSTALAR}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${NOMBRE} ${VERSION}"

; ---- Pantallas (las rutas relativas son desde esta carpeta) ----
!define MUI_ICON "../../src/StockVentas.Escritorio/Recursos/icono.ico"
!define MUI_UNICON "../../src/StockVentas.Escritorio/Recursos/icono.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\StockVentas.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir ${NOMBRE}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SpanishInternational"

; ---- Lo que muestra Windows en las propiedades del instalador ----
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "ProductName" "Sistema de Gestión de Stock y Ventas"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "FileDescription" "Instalador de ${NOMBRE}"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "CompanyName" "StockVentas"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_SPANISHINTERNATIONAL} "LegalCopyright" ""

; ---- Instalar ----
Section "Programa"
  SetOutPath "$INSTDIR"
  File "${ORIGEN}/StockVentas.exe"
  File "${ORIGEN}/LEEME.txt"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"

  CreateShortcut "$SMPROGRAMS\${NOMBRE}.lnk" "$INSTDIR\StockVentas.exe"
  CreateShortcut "$DESKTOP\${NOMBRE}.lnk" "$INSTDIR\StockVentas.exe"

  ; Para que aparezca en Configuración > Aplicaciones (y se pueda desinstalar desde ahí)
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "DisplayName" "${NOMBRE}"
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "Publisher" "StockVentas"
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "DisplayIcon" "$INSTDIR\StockVentas.exe"
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${CLAVE_DESINSTALAR}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegDWORD HKCU "${CLAVE_DESINSTALAR}" "NoModify" 1
  WriteRegDWORD HKCU "${CLAVE_DESINSTALAR}" "NoRepair" 1
SectionEnd

; ---- Desinstalar: borra el programa y los accesos, NO los datos (%LOCALAPPDATA%\StockVentas) ----
Section "Uninstall"
  Delete "$INSTDIR\StockVentas.exe"
  Delete "$INSTDIR\LEEME.txt"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir "$INSTDIR"

  Delete "$SMPROGRAMS\${NOMBRE}.lnk"
  Delete "$DESKTOP\${NOMBRE}.lnk"
  DeleteRegKey HKCU "${CLAVE_DESINSTALAR}"
SectionEnd
