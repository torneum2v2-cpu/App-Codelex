# Módulo de órdenes

## Propósito

Crear órdenes de limpieza a partir de una cotización (personal, vehículo, fechas y turno), ver y administrar el estado de las órdenes, y facturar las completadas. Los productos se descuentan del inventario, los equipos se asignan solos y a la orden solo se asigna personal operativo (los supervisores y administradores no aparecen en la lista de empleados), con el mínimo que pide la cotización y la posibilidad de agregar más. Un empleado puede estar en varias órdenes pendientes, pero solo en una orden "En proceso" a la vez: la lista marca a los ocupados y el cambio a "En proceso" se rechaza si alguno ya está en otra. Una orden solo se completa con el **control de calidad**: se revisan una por una todas sus actividades y, hasta que todas estén marcadas, la orden sigue en proceso. Al aprobarlo queda guardado quién lo revisó, cuándo y una nota opcional. Después se registra si el cliente quedó conforme. Toda orden nueva nace en **Pendiente** (no se puede elegir otro estado) y avanza paso a paso: Pendiente → En proceso → Completada (solo con el control de calidad); se puede cancelar mientras no esté cerrada. La conformidad del cliente queda "Sin evaluar" hasta que se registra. Una orden en proceso no vuelve a pendiente. Una cotización solo puede dar una orden.

**Permisos:** el administrador ve y gestiona todas las órdenes y cotizaciones. El supervisor solo ve y gestiona las órdenes donde él es el supervisor y las cotizaciones que él hizo, y solo puede crear órdenes a su nombre. Al cancelar una orden pendiente, los productos vuelven al inventario; si ya estaba en proceso, no vuelven porque ya se usaron.

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `ingresar-ordenes.xaml(.cs)` | Asistente de 3 pasos para crear una orden. Se abre directo desde el menú; la cotización se elige con la lupa. |
| `control-calidad.xaml(.cs)` | Lista de revisión de las actividades de una orden en proceso; el botón para aprobar y completar la orden se activa solo cuando todo está revisado. |
| `gestion-ordenes.xaml(.cs)` | Tabla de órdenes, detalle, actividades hechas, cambio de estado, factura y conformidad. |
| `seleccionar-cotizacion.xaml(.cs)` | Cuadro para elegir, crear o imprimir la cotización de la orden. Solo muestra cotizaciones vigentes y sin orden, primero las disponibles; las vencidas ya no aparecen. |

## Dependencias

- Clases `Orden`, `DatosOrden`, `GestionOrdenesBD`, `Cliente` y `Vehiculo` de `sistema-AccesoDatos`.
- Procedimientos: `sp_ListarCotizacionesOrden`, `sp_DetalleCotizacion`, `sp_ResumenCotizacion`, `sp_ListarEmpleadosOrden`, `sp_ListarSupervisoresOrden`, `sp_InsertarOrden`, `sp_ListarOrdenesGestion`, `sp_DetalleOrdenGestion`, `sp_ListasOrdenGestion`, `sp_CambiarEstadoOrden`, `sp_ListarActividadesPorOrden`, `sp_MarcarActividadOrden`, `sp_CompletarOrdenConControl`, `sp_RegistrarConformidadOrden`.
- Tablas: `ordenes`, `orden_empleados`, `orden_productos`, `orden_equipos`, `orden_actividades`, `estados_orden`.
- Módulos: `sistema-FacturasCotizaciones`, `sistema-Clientes`, `sistema-Vehiculos`.

## Cómo ejecutarlo

1. Tener SQL Server y crear la base ejecutando `sistema-BaseDatos/codelex-base-completa.sql` (se puede repetir sin problema).
2. Poner el nombre del servidor en `Codelex/sistema-AccesoDatos/conexion.cs`.
3. Desde la raíz del repositorio: `dotnet run --project Codelex/Codelex.csproj` (Windows, .NET 10).
4. Iniciar sesión y entrar por el menú: **Órdenes → Ingresar orden** o **Gestión de órdenes**.
