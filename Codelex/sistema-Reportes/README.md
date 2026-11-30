# Módulo de reportes

## Propósito

Reportes de órdenes, asistencia y empleados con filtros, gráficos, exportación a CSV e impresión (o PDF) del resumen y el detalle. La asistencia sale ordenada por empleado y, dentro de cada uno, por fecha, con un resumen por empleado: horas trabajadas, horas esperadas (44 horas por semana: lunes a viernes 8 h y sábado 4 h), cumplimiento y un indicador (Cumple 95% o más, Aceptable 75% a 94%, Bajo, Sin asistencia). El reporte de empleados trae el mismo indicador junto con las órdenes atendidas.

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `reportes.xaml(.cs)` | Pantalla con filtros, indicadores, gráficos y tabla del reporte elegido. |

## Dependencias

- Clases `ReporteBD` y `Empleado` de `sistema-AccesoDatos`.
- Procedimientos: `sp_ReporteOrdenes`, `sp_ReporteAsistencia`, `sp_ReporteEmpleados`, `sp_ListarEstadosOrden`, `sp_ListarServicios`, `sp_ListarCargos`.
- Tablas: `ordenes`, `asistencias`, `empleados`.

## Cómo ejecutarlo

1. Tener SQL Server y crear la base ejecutando `sistema-BaseDatos/codelex-base-completa.sql` (se puede repetir sin problema).
2. Poner el nombre del servidor en `Codelex/sistema-AccesoDatos/conexion.cs`.
3. Desde la raíz del repositorio: `dotnet run --project Codelex/Codelex.csproj` (Windows, .NET 10).
4. Iniciar sesión y entrar por el menú: **Reportes**.
