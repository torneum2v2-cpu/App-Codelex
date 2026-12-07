# Base de datos

## Propósito

Scripts de SQL Server de Codelex: tablas, tipos, datos fijos (servicios, actividades, roles, formas de pago, parámetros de costeo), procedimientos almacenados y disparadores de bitácora.

## Archivos

| Archivo | Contenido | Cuándo usarlo |
|---|---|---|
| `codelex-tablas.sql` | Crea la base, las tablas, los tipos y los datos iniciales | Para crear la base desde cero |
| `codelex-procedimientos.sql` | Solo funciones, procedimientos y disparadores | Después de `codelex-tablas.sql`, o cuando cambie un procedimiento |
| `codelex-base-completa.sql` | Todo junto, más los cambios para bases de versiones anteriores (incluye el cambio de nombres de tablas y campos) | Para crear la base o para poner al día una que ya existe |

Los usuarios llevan `intentos_fallidos`, `bloqueado_hasta` (bloqueo de 15 minutos tras 3 contraseñas malas) y `cambiar_contrasena` (contraseña temporal); una base nueva crea el usuario `admin`. Las actividades son independientes de los servicios (`servicio_actividades`) y las unidades de medida están en `unidades_medida`. La asistencia se importa con `sp_ValidarImportacionAsistencia` y `sp_ImportarAsistencia` (tipo `tipo_asistencia_importar`), y los reportes usan `fn_DiasLaborales` y `fn_IndicadorHoras` (44 horas por semana). Las facturas anuladas quedan con estado `Anulada` y la orden se puede facturar otra vez. Los ajustes de inventario se guardan en `ajustes_inventario`. El control de calidad de las órdenes guarda quién marcó cada actividad y cuándo (`orden_actividades`) y quién aprobó la orden (`ordenes.control_calidad_*`). Las tablas tienen índices en las llaves que más se consultan (órdenes, abonos, asistencias, bitácora). Cada cargo tiene un rol (`cargos.rol_id`) y el usuario de un empleado toma siempre el rol de su cargo. Cada abono guarda a qué cuotas se aplicó (`abono_cuotas`) para poder deshacer el último abono sin borrarlo. Cada cotización guarda qué usuario la hizo (`cotizaciones.usuario_id`) y una cotización solo puede dar una orden (índice único `UX_ORDENES_cotizacion`). Un cliente no puede tener dos locaciones con el mismo nombre.

Los tres se pueden ejecutar varias veces sin errores y sin duplicar datos. Cada cambio en la base se agrega en los tres archivos.

## Nombres

- Tablas en plural y minúscula (`clientes`, `detalles_factura`).
- Campos en singular y con guion bajo (`fecha_registro`, `nombre_cliente`).
- Los RTN e identidades se guardan siempre sin guiones.

## Dependencias

- SQL Server 2019 o superior.

## Cómo ejecutarlo

1. Abrir `codelex-base-completa.sql` en SQL Server Management Studio.
2. Ejecutarlo completo (F5).
3. Cada cambio posterior se aplica volviendo a ejecutar el mismo archivo.
