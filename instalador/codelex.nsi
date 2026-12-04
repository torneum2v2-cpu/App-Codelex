; Instalador de Codelex (NSIS). Instala el programa y crea config.json con la conexion a Azure SQL.
; Compilar (Windows o Linux):  makensis -DORIGEN=ruta/de/publicar instalador/codelex.nsi
; Opcional: -DCLAVE=contrasena  mete la contrasena de codelex_app dentro del instalador (no la subas a GitHub).
Unicode true
!define NOMBRE "Codelex"
!define VERSION "1.0.0"
!define SERVIDOR "codelex.database.windows.net"
!define BASE "Codelex"
!define USUARIO "codelex_app"
!ifndef ORIGEN
  !define ORIGEN "../publicar"
!endif
!ifndef ICONO
  !define ICONO "../Codelex/sistema-Comunes/codelex.ico"
!endif

Name "${NOMBRE}"
OutFile "Instalador-Codelex.exe"
InstallDir "$PROGRAMFILES64\${NOMBRE}"
InstallDirRegKey HKLM "Software\${NOMBRE}" "Carpeta"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!include MUI2.nsh
!include nsDialogs.nsh
!include LogicLib.nsh
!include FileFunc.nsh

!define MUI_ICON "${ICONO}"
!define MUI_UNICON "${ICONO}"
!define MUI_FINISHPAGE_RUN "$INSTDIR\Codelex.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir Codelex"

Var Dialogo
Var CuadroClave
Var Clave

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
Page custom PaginaClave PaginaClaveSalir
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Function .onInit
  ${GetParameters} $R0
  ${GetOptions} $R0 "/CLAVE=" $Clave
FunctionEnd

; Pide la contrasena de la base, salvo que ya venga en el instalador, en /CLAVE= o en un config.json junto al instalador.
Function PaginaClave
  !ifdef CLAVE
    Abort
  !endif
  ${If} $Clave != ""
    Abort
  ${EndIf}
  ${If} ${FileExists} "$EXEDIR\config.json"
    Abort
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\config.json"
    Abort
  ${EndIf}
  !insertmacro MUI_HEADER_TEXT "Conexion a la base de datos" "Escriba la contrasena del usuario de la base (${USUARIO})."
  nsDialogs::Create 1018
  Pop $Dialogo
  ${NSD_CreateLabel} 0 0 100% 36u "Codelex se conecta a la base en Azure (${SERVIDOR}). Pida la contrasena del usuario ${USUARIO} a quien administra el sistema. Use solo letras, numeros y simbolos comunes (sin comillas, punto y coma ni barra invertida)."
  Pop $0
  ${NSD_CreateLabel} 0 44u 100% 10u "Contrasena:"
  Pop $0
  ${NSD_CreatePassword} 0 56u 100% 12u ""
  Pop $CuadroClave
  nsDialogs::Show
FunctionEnd

Function PaginaClaveSalir
  ${NSD_GetText} $CuadroClave $Clave
  ${If} $Clave == ""
    MessageBox MB_ICONEXCLAMATION "Escriba la contrasena para continuar."
    Abort
  ${EndIf}
  StrCpy $1 0
  ${Do}
    StrCpy $2 $Clave 1 $1
    ${If} $2 == ""
      ${Break}
    ${EndIf}
    ${If} $2 == ";"
    ${OrIf} $2 == '"'
    ${OrIf} $2 == "\"
      MessageBox MB_ICONEXCLAMATION "La contrasena no puede tener comillas, punto y coma ni barra invertida."
      Abort
    ${EndIf}
    IntOp $1 $1 + 1
  ${Loop}
FunctionEnd

Section "Codelex" SecPrincipal
  SetShellVarContext all
  SetOutPath "$INSTDIR"
  File /r /x *.pdb "${ORIGEN}/*.*"

  ; config.json: del instalador (/DCLAVE), de la contrasena escrita, o copiado de junto al instalador
  !ifdef CLAVE
    StrCpy $Clave "${CLAVE}"
  !endif
  ${If} ${FileExists} "$EXEDIR\config.json"
    CopyFiles /SILENT "$EXEDIR\config.json" "$INSTDIR\config.json"
  ${ElseIf} $Clave != ""
    FileOpen $0 "$INSTDIR\config.json" w
    FileWrite $0 '{"conexion": "Server=tcp:${SERVIDOR},1433;Initial Catalog=${BASE};User ID=${USUARIO};Password=$Clave;Encrypt=True;TrustServerCertificate=False;Connect Timeout=30"}'
    FileClose $0
  ${EndIf}

  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  CreateDirectory "$SMPROGRAMS\${NOMBRE}"
  CreateShortcut "$SMPROGRAMS\${NOMBRE}\${NOMBRE}.lnk" "$INSTDIR\Codelex.exe"
  CreateShortcut "$SMPROGRAMS\${NOMBRE}\Desinstalar.lnk" "$INSTDIR\Desinstalar.exe"
  CreateShortcut "$DESKTOP\${NOMBRE}.lnk" "$INSTDIR\Codelex.exe"
  WriteRegStr HKLM "Software\${NOMBRE}" "Carpeta" "$INSTDIR"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NOMBRE}" "DisplayName" "${NOMBRE}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NOMBRE}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NOMBRE}" "DisplayIcon" "$INSTDIR\Codelex.exe"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NOMBRE}" "UninstallString" "$INSTDIR\Desinstalar.exe"
SectionEnd

Section "Uninstall"
  SetShellVarContext all
  Delete "$DESKTOP\${NOMBRE}.lnk"
  RMDir /r "$SMPROGRAMS\${NOMBRE}"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NOMBRE}"
  DeleteRegKey HKLM "Software\${NOMBRE}"
SectionEnd
