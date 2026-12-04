# Instalador de Codelex (rama sistema-azure)

1. Publicar el programa (autocontenido, incluye .NET):
   `dotnet publish Codelex/Codelex.csproj -c Release -r win-x64 --self-contained true -o publicar`
2. Instalar NSIS (https://nsis.sourceforge.io) y compilar:
   `makensis -DORIGEN=publicar instalador/codelex.nsi`
   Genera `Instalador-Codelex.exe` (no se sube a GitHub).

## La contrasena de la base (usuario codelex_app)
El instalador la usa para crear `config.json` en la carpeta del programa. Hay tres formas:
- Sin hacer nada: durante la instalacion pide la contrasena.
- Un `config.json` junto al instalador: lo copia y no pregunta.
- `/CLAVE=contrasena` al ejecutar el instalador (instalacion silenciosa: `/S /CLAVE=...`), o `-DCLAVE=contrasena` al compilar para dejarla dentro del instalador.

No suba contrasenas a GitHub. El servidor, la base y el usuario estan al inicio de `codelex.nsi`.
