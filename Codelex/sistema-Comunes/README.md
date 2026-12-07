# Módulo de elementos comunes

## Propósito

Ventanas y utilidades que usan todos los módulos: cuadro de mensajes y de confirmación con el diseño de Codelex, impresión de documentos, ventana de carga y manejo de la foto de perfil.

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `ventana-codelex.cs` | Ventana base: todas las pantallas heredan de ella y reciben ya hechos arrastrar, minimizar, cerrar, mensajes con el título de la pantalla (`mostrarAviso`, `mostrarError`, `mostrarMensaje`, `preguntar`), búsqueda con pausa al escribir (`buscarConRetraso`), teclas permitidas (`soloNumeros`, `soloDecimales`) y ayudas como `idSeleccionado`. |
| `ventana-busqueda.cs` | Ventana base para las pantallas de gestión con búsqueda (clientes, empleados, usuarios, vehículos): trae ya hechos Mostrar todos, Activos, Inactivos, Enter y la búsqueda por criterio. |
| `elegir-de-lista.xaml(.cs)` | Una sola ventana para buscar y elegir un cliente, un empleado u otro elemento: se le dan los textos, las columnas y el método de búsqueda. |
| `item-lista.cs` | Elemento de las listas desplegables (identificador + texto). |
| `mensaje-codelex.xaml(.cs)` | Cuadro de mensaje de éxito o error, y de pregunta Sí/No (`preguntar`), con el estilo de la aplicación. |
| `formato-telefono.cs` | Muestra el teléfono guardado (8 dígitos) como `+504 XXXX-XXXX` en las tablas. |
| `impresion-documento.cs` | Arma facturas y cotizaciones para imprimir; con "Microsoft Print to PDF" se guardan como PDF. |
| `cargando.xaml(.cs)` | Ventana de carga que se muestra mientras se abre otra pantalla. |
| `foto-perfil.cs` | Convierte la foto de perfil en imagen y la reduce para guardarla. |

## Dependencias

- Ninguna base de datos propia; la foto se guarda con `FotoPerfilBD` de `sistema-AccesoDatos`.

## Cómo ejecutarlo

1. Tener SQL Server y crear la base ejecutando `sistema-BaseDatos/codelex-base-completa.sql` (se puede repetir sin problema).
2. Poner el nombre del servidor en `Codelex/sistema-AccesoDatos/conexion.cs`.
3. Desde la raíz del repositorio: `dotnet run --project Codelex/Codelex.csproj` (Windows, .NET 10).
4. Iniciar sesión y entrar por el menú: no tiene una entrada propia; se muestra desde los demás módulos.
