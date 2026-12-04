-- PASO 3: ejecutar conectado a la base de datos CODELEX.
CREATE USER codelex_app FOR LOGIN codelex_app;
GO
-- Solo leer, escribir y ejecutar procedimientos dentro de esta base (nada de administrar).
ALTER ROLE db_datareader ADD MEMBER codelex_app;
ALTER ROLE db_datawriter ADD MEMBER codelex_app;
GRANT EXECUTE TO codelex_app;
GO
