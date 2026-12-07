# Módulo de acceso a datos

## Propósito

Todas las llamadas a SQL Server. Las pantallas no escriben consultas: solo llaman a procedimientos almacenados a través de estas clases, que también concentran las validaciones.

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `conexion.cs` | Abre la conexión con SQL Server y envía el usuario de la sesión para la bitácora. |
| `base-datos.cs` | Clase base de todas las clases de datos (`Usuario`, `UsuarioBD`, `Cliente`, `Empleado`, `Orden`...): crea comandos de procedimiento (`procedimiento`), consulta (`consultar`), ejecuta con resultado y mensaje (`ejecutar`) o sin respuesta (`ejecutarSinRespuesta`), envía listas (`agregarLista`) y lista servicios. |
| `validacion.cs` | Reglas de validación para datos de Honduras. `BaseDatos` hereda de esta clase, así que todas las clases de datos las usan sin repetirlas. Identidad (13 dígitos) y RTN (14) con departamento, municipio, año y consecutivo; teléfono de 8 dígitos (empieza con 2, 3, 7, 8 o 9, no todo ceros); correo con el formato de Google/RFC 5322 (antes de la @ de 6 a 30 letras, números o puntos, en cualquier dominio); nombres con letras del español, con vocal y sin repeticiones ni palabras de relleno (criterio del RNP, que no inscribe nombres contrarios a la moral y las buenas costumbres); empresa de 3 a 50 caracteres; dirección; placa; usuario y contraseña. Ayudantes: `primerError`, `convertirDecimal`, `convertirEntero`. También da el formato `+504 XXXX-XXXX`. |
| `sesion.cs` | Datos del usuario que inició sesión y su nivel de acceso. |
| `cliente.cs, empleado.cs, vehiculo.cs, locacion.cs` | Clientes, empleados, vehículos y locaciones. |
| `datos-orden.cs, gestion-ordenes-bd.cs, mi-trabajo-bd.cs` | Órdenes, gestión de órdenes y órdenes del empleado. |
| `facturacion.cs` | Cotizaciones, facturas, cuotas y abonos. |
| `inventario-bd.cs, reportes-bd.cs` | Inventario y reportes. |
| `servicio-bd.cs` | Servicios, actividades independientes (varios servicios o sueltas), unidades de medida y la liga de productos y equipos con las actividades. |
| `asistencia-bd.cs` | Importación de asistencia desde un CSV: lee el archivo, revisa cada fila (identidad, fecha, horas, duplicados, empleado) y guarda todo o nada. |
| `usuario.cs, usuario-bd.cs, foto-perfil-bd.cs, cuentas-recordadas.cs` | Inicio de sesión, usuarios, foto de perfil y cuentas recordadas. |

## Dependencias

- Paquete NuGet `Microsoft.Data.SqlClient`.
- Base de datos creada con `sistema-BaseDatos/codelex-base-completa.sql`.

## Cómo ejecutarlo

1. Tener SQL Server y crear la base ejecutando `sistema-BaseDatos/codelex-base-completa.sql` (se puede repetir sin problema).
2. Poner el nombre del servidor en `Codelex/sistema-AccesoDatos/conexion.cs`.
3. Desde la raíz del repositorio: `dotnet run --project Codelex/Codelex.csproj` (Windows, .NET 10).
4. Iniciar sesión y entrar por el menú: no se abre desde el menú; lo usan todos los módulos.
