# Codelex en Azure SQL

Esta rama (`sistema-azure`) permite usar la base en Azure SQL Database. La rama `sistema-actualizado` sigue funcionando con SQL Server local.

## Cómo elige el programa la conexión
1. Variable de entorno `CODELEX_CONEXION` (si existe).
2. Archivo `config.json` junto a la `.exe` (campo `conexion`).
3. La conexión local de siempre (`localhost\SQLEXPRESS`).

`config.json` lleva la contraseña: **no se sube a GitHub** (está en `.gitignore`). Use `Codelex/config.ejemplo.json` como plantilla.

## Pasos
1. En el portal de Azure cree una base SQL (oferta gratuita) llamada **Codelex** y abra el firewall del servidor para las IP necesarias.
2. Ejecute `1-codelex-azure.sql` en la base **Codelex** (es el script completo sin `CREATE DATABASE` ni `USE`).
3. Ejecute `2-usuario-app.sql` en la base **master** (cambie antes la contraseña).
4. Ejecute `3-permisos-app.sql` en la base **Codelex**.
5. Copie `Codelex/config.ejemplo.json` como `Codelex/config.json` y ponga el servidor y la contraseña del usuario `codelex_app` (no la del administrador).
6. Incluya `config.json` en el instalador junto a la `.exe`.

Nota: estos scripts no se han probado todavía en un Azure real. Si algún paso da error, revisar el mensaje y ajustar el script.
