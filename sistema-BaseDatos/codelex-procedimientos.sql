USE Codelex
GO

IF DB_NAME() <> 'Codelex'
BEGIN
	RAISERROR('No se pudo usar la base Codelex.', 16, 1);
	SET NOEXEC ON;
END
GO

-- Necesario para el indice filtrado de FACTURAS (SSMS y la aplicacion ya lo traen activado)
SET QUOTED_IDENTIFIER ON;
GO

-- Procedimientos que ya no se usan (se borran si la base es de una version anterior)
DROP PROCEDURE IF EXISTS sp_BuscarUsuarioRecuperacion;
DROP PROCEDURE IF EXISTS sp_EliminarPasskey;
DROP PROCEDURE IF EXISTS sp_EliminarUsuario;
DROP PROCEDURE IF EXISTS sp_ListarLocaciones;
DROP PROCEDURE IF EXISTS sp_EliminarEmpleado;
DROP PROCEDURE IF EXISTS sp_RegistrarAsistencia;
DROP PROCEDURE IF EXISTS sp_BuscarOrdenes;
DROP PROCEDURE IF EXISTS sp_ObtenerOrden;
DROP PROCEDURE IF EXISTS sp_ListarEmpleadosPorOrden;
DROP PROCEDURE IF EXISTS sp_ListarProductosPorOrden;
DROP PROCEDURE IF EXISTS sp_ListarEquiposPorOrden;
DROP PROCEDURE IF EXISTS sp_ActualizarOrden;
DROP PROCEDURE IF EXISTS sp_DevolverEquipoOrden;
DROP PROCEDURE IF EXISTS sp_BuscarFacturas;
DROP PROCEDURE IF EXISTS sp_PagarFactura;
DROP PROCEDURE IF EXISTS sp_ListarCuotasPorFactura;
DROP PROCEDURE IF EXISTS sp_ListarCuentasPorCobrar;
DROP PROCEDURE IF EXISTS sp_ListarBitacora;
DROP PROCEDURE IF EXISTS sp_ReporteFacturacion;
DROP PROCEDURE IF EXISTS sp_ReporteInventarioBajo;
GO

-- Login y recuperación de contraseña

CREATE OR ALTER PROCEDURE sp_ObtenerUsuarioLogin
	@usuario VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT u.usuario_id,
		   u.empleado_id,
		   u.usuario,
		   u.contrasena_hash,
		   u.passkey_id,
		   u.passkey_clave,
		   e.nombre_empleado,
		   e.apellido_empleado,
		   c.nombre_cargo,
		   ISNULL(r.nombre_rol, '') AS rol,
		   u.estado_usuario,
		   e.estado_empleado,
		   u.cambiar_contrasena,
		   CASE WHEN u.bloqueado_hasta IS NOT NULL AND u.bloqueado_hasta > GETDATE() THEN 1 ELSE 0 END AS bloqueado,
		   CASE WHEN u.bloqueado_hasta IS NOT NULL AND u.bloqueado_hasta > GETDATE()
				THEN CEILING(DATEDIFF(SECOND, GETDATE(), u.bloqueado_hasta) / 60.0) ELSE 0 END AS minutos_bloqueo,
		   ISNULL(e.correo_empleado, '') AS correo_empleado
	FROM usuarios u
	INNER JOIN empleados e ON e.empleado_id = u.empleado_id
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	LEFT JOIN roles r ON r.rol_id = u.rol_id
	WHERE u.usuario = @usuario;
END
GO

-- Cada contraseña mala suma un intento; al tercero la cuenta se bloquea 15 minutos.
CREATE OR ALTER PROCEDURE sp_RegistrarIntentoFallido
	@usuario VARCHAR(50),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @intentos INT;

	SELECT @intentos = intentos_fallidos + 1 FROM usuarios WHERE usuario = @usuario;

	IF @intentos IS NULL
		RETURN;

	IF @intentos >= 3
	BEGIN
		UPDATE usuarios SET intentos_fallidos = 0, bloqueado_hasta = DATEADD(MINUTE, 15, GETDATE())
		WHERE usuario = @usuario;

		SET @resultado = 1;
		SET @mensaje = 'Cuenta bloqueada por 15 minutos.';
		RETURN;
	END

	UPDATE usuarios SET intentos_fallidos = @intentos WHERE usuario = @usuario;

	SET @mensaje = 'Intento fallido ' + CAST(@intentos AS VARCHAR(2)) + ' de 3.';
END
GO

-- Al entrar bien se borran los intentos fallidos.
CREATE OR ALTER PROCEDURE sp_LimpiarIntentosLogin
	@usuario VARCHAR(50),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE usuarios SET intentos_fallidos = 0, bloqueado_hasta = NULL
	WHERE usuario = @usuario AND (intentos_fallidos <> 0 OR bloqueado_hasta IS NOT NULL);

	SET @resultado = 1;
	SET @mensaje = '';
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarContrasena
	@usuario_id INT,
	@nuevo_hash VARCHAR(255),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id)
	BEGIN
		SET @mensaje = 'El usuario no existe.';
		RETURN;
	END

	IF @nuevo_hash IS NULL OR LTRIM(RTRIM(@nuevo_hash)) = ''
	BEGIN
		SET @mensaje = 'La contraseña no puede estar vacía.';
		RETURN;
	END

	UPDATE usuarios
	SET contrasena_hash = @nuevo_hash,
		cambiar_contrasena = 0
	WHERE usuario_id = @usuario_id;

	SET @resultado = 1;
	SET @mensaje = 'La contraseña se cambió correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarContrasenaPorCorreo
	@correo VARCHAR(50),
	@contrasena_hash VARCHAR(255),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @correo = LTRIM(RTRIM(ISNULL(@correo, '')));

	DECLARE @cantidad INT;

	SELECT @cantidad = COUNT(1)
	FROM usuarios u
	INNER JOIN empleados e ON e.empleado_id = u.empleado_id
	WHERE e.correo_empleado = @correo;

	IF @cantidad = 0
	BEGIN
		SET @mensaje = 'No existe un usuario asociado a ese correo.';
		RETURN;
	END

	IF @cantidad > 1
	BEGIN
		SET @mensaje = 'Hay más de un usuario con ese correo. Contacta a soporte.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM usuarios u
			   INNER JOIN empleados e ON e.empleado_id = u.empleado_id
			   WHERE e.correo_empleado = @correo AND (u.estado_usuario = 0 OR e.estado_empleado = 0))
	BEGIN
		SET @mensaje = 'El usuario está desactivado. Contacta al administrador.';
		RETURN;
	END

	UPDATE u
	SET u.contrasena_hash = @contrasena_hash,
		u.cambiar_contrasena = 0,
		u.intentos_fallidos = 0,
		u.bloqueado_hasta = NULL
	FROM usuarios u
	INNER JOIN empleados e ON e.empleado_id = u.empleado_id
	WHERE e.correo_empleado = @correo;

	SET @resultado = 1;
	SET @mensaje = 'Contraseña cambiada correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_GuardarPasskey
	@usuario_id INT,
	@passkey_id VARBINARY(1023),
	@passkey_clave VARBINARY(1024),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id)
	BEGIN
		SET @mensaje = 'El usuario no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id AND passkey_id IS NOT NULL)
	BEGIN
		SET @mensaje = 'Este usuario ya tiene un teléfono registrado.';
		RETURN;
	END

	UPDATE usuarios
	SET passkey_id = @passkey_id,
		passkey_clave = @passkey_clave
	WHERE usuario_id = @usuario_id;

	SET @resultado = 1;
	SET @mensaje = 'Teléfono registrado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ExisteCorreoEmpleado
	@correo VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT COUNT(1) AS cantidad
	FROM empleados
	WHERE correo_empleado = LTRIM(RTRIM(@correo));
END
GO

-- Usuarios

CREATE OR ALTER PROCEDURE sp_BuscarUsuarios
	@texto VARCHAR(50) = NULL,
	@buscar_por VARCHAR(10) = NULL,
	@estado BIT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));
	SET @buscar_por = UPPER(LTRIM(RTRIM(ISNULL(@buscar_por, ''))));

	SELECT u.usuario_id, u.empleado_id, u.usuario, u.rol_id, u.estado_usuario,
		   e.nombre_empleado, e.apellido_empleado, e.correo_empleado, e.telefono_empleado,
		   r.nombre_rol AS rol,
		   ISNULL(c.nombre_cargo, '') AS nombre_cargo,
		   CASE WHEN u.estado_usuario = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM usuarios u
	INNER JOIN empleados e ON e.empleado_id = u.empleado_id
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	LEFT JOIN roles r ON r.rol_id = u.rol_id
	WHERE (@estado IS NULL OR u.estado_usuario = @estado)
	  AND (@texto = ''
		   OR (@buscar_por = 'NOMBRE'
			   AND (e.nombre_empleado LIKE '%' + @texto + '%'
					OR e.apellido_empleado LIKE '%' + @texto + '%'
					OR ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '') LIKE '%' + @texto + '%'))
		   OR (@buscar_por = 'USUARIO'
			   AND u.usuario LIKE '%' + @texto + '%')
		   OR (@buscar_por = 'CORREO'
			   AND e.correo_empleado LIKE '%' + @texto + '%')
		   OR (@buscar_por = 'ROL'
			   AND r.nombre_rol LIKE '%' + @texto + '%')
		   OR (@buscar_por NOT IN ('NOMBRE', 'USUARIO', 'CORREO', 'ROL')
			   AND (u.usuario LIKE '%' + @texto + '%'
					OR e.nombre_empleado LIKE '%' + @texto + '%'
					OR e.apellido_empleado LIKE '%' + @texto + '%'
					OR e.correo_empleado LIKE '%' + @texto + '%'
					OR r.nombre_rol LIKE '%' + @texto + '%')))
	ORDER BY e.nombre_empleado, e.apellido_empleado;
END
GO

CREATE OR ALTER PROCEDURE sp_BuscarEmpleadosSinUsuario
	@texto VARCHAR(50) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));

	SELECT e.empleado_id, e.nombre_empleado, e.apellido_empleado, e.identidad,
		   e.telefono_empleado, e.correo_empleado, c.nombre_cargo,
		   ISNULL(r.nombre_rol, '') AS rol_cargo
	FROM empleados e
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	LEFT JOIN roles r ON r.rol_id = c.rol_id
	WHERE NOT EXISTS (SELECT 1 FROM usuarios u WHERE u.empleado_id = e.empleado_id)
	  AND (@texto = ''
		   OR e.identidad LIKE '%' + @texto + '%'
		   OR e.nombre_empleado LIKE '%' + @texto + '%'
		   OR e.apellido_empleado LIKE '%' + @texto + '%'
		   OR ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '') LIKE '%' + @texto + '%')
	ORDER BY e.nombre_empleado, e.apellido_empleado;
END
GO

CREATE OR ALTER PROCEDURE sp_ExisteUsuario
	@usuario VARCHAR(50),
	@excluir_usuario_id INT = 0
AS
BEGIN
	SET NOCOUNT ON;

	SELECT COUNT(1) AS cantidad
	FROM usuarios
	WHERE usuario = LTRIM(RTRIM(@usuario))
	  AND usuario_id <> @excluir_usuario_id;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarUsuario
	@empleado_id INT,
	@usuario VARCHAR(50),
	@contrasena_hash VARCHAR(255),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @usuario = LTRIM(RTRIM(ISNULL(@usuario, '')));

	IF @usuario = ''
	BEGIN
		SET @mensaje = 'El usuario es obligatorio.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM empleados WHERE empleado_id = @empleado_id)
	BEGIN
		SET @mensaje = 'El empleado no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM usuarios WHERE empleado_id = @empleado_id)
	BEGIN
		SET @mensaje = 'Ese empleado ya tiene un usuario.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM usuarios WHERE usuario = @usuario)
	BEGIN
		SET @mensaje = 'Ya existe un usuario con ese nombre.';
		RETURN;
	END

	-- El rol sale del cargo del empleado
	DECLARE @rol_id INT = (SELECT c.rol_id
						   FROM empleados e
						   INNER JOIN cargos c ON c.cargo_id = e.cargo_id
						   WHERE e.empleado_id = @empleado_id);

	IF @rol_id IS NULL
	BEGIN
		SET @mensaje = 'El cargo del empleado no tiene un rol asignado.';
		RETURN;
	END

	INSERT INTO usuarios (empleado_id, usuario, contrasena_hash, rol_id)
	VALUES (@empleado_id, @usuario, @contrasena_hash, @rol_id);

	SET @resultado = 1;
	SET @mensaje = 'Usuario creado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ActualizarUsuario
	@usuario_id INT,
	@usuario VARCHAR(50),
	@contrasena_hash VARCHAR(255) = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @usuario = LTRIM(RTRIM(ISNULL(@usuario, '')));

	IF NOT EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id)
	BEGIN
		SET @mensaje = 'El usuario no existe.';
		RETURN;
	END

	IF @usuario = ''
	BEGIN
		SET @mensaje = 'El usuario es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM usuarios
			   WHERE usuario = @usuario
				 AND usuario_id <> @usuario_id)
	BEGIN
		SET @mensaje = 'Ya existe otro usuario con ese nombre.';
		RETURN;
	END

	-- El rol sale del cargo del empleado
	DECLARE @rol_id INT = (SELECT c.rol_id
						   FROM usuarios u
						   INNER JOIN empleados e ON e.empleado_id = u.empleado_id
						   INNER JOIN cargos c ON c.cargo_id = e.cargo_id
						   WHERE u.usuario_id = @usuario_id);

	IF @rol_id IS NULL
	BEGIN
		SET @mensaje = 'El cargo del empleado no tiene un rol asignado.';
		RETURN;
	END

	-- Si la contraseña viene vacia, se deja la que ya tenia
	UPDATE usuarios
	SET usuario = @usuario,
		rol_id = @rol_id,
		contrasena_hash = CASE WHEN ISNULL(@contrasena_hash, '') = ''
							   THEN contrasena_hash
							   ELSE @contrasena_hash END
	WHERE usuario_id = @usuario_id;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN ISNULL(@contrasena_hash, '') = ''
						THEN 'Usuario actualizado correctamente.'
						ELSE 'Usuario y contraseña actualizados correctamente.' END;
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoUsuario
	@usuario_id INT,
	@estado_usuario BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id)
	BEGIN
		SET @mensaje = 'El usuario no existe.';
		RETURN;
	END

	-- Una cuenta sin rol (cargo sin acceso, por ejemplo Operario) no se puede activar
	IF @estado_usuario = 1 AND EXISTS (SELECT 1 FROM usuarios WHERE usuario_id = @usuario_id AND rol_id IS NULL)
	BEGIN
		SET @mensaje = 'El cargo de este usuario no tiene acceso al sistema; no se puede activar.';
		RETURN;
	END

	-- No se puede desactivar al unico administrador activo (nadie podria gestionar usuarios)
	IF @estado_usuario = 0
	AND EXISTS (SELECT 1 FROM usuarios u INNER JOIN roles r ON r.rol_id = u.rol_id
				WHERE u.usuario_id = @usuario_id AND r.nombre_rol = 'Usuario Avanzado' AND u.estado_usuario = 1)
	AND NOT EXISTS (SELECT 1 FROM usuarios u
					INNER JOIN roles r ON r.rol_id = u.rol_id
					INNER JOIN empleados e ON e.empleado_id = u.empleado_id
					WHERE r.nombre_rol = 'Usuario Avanzado' AND u.estado_usuario = 1
					  AND e.estado_empleado = 1 AND u.usuario_id <> @usuario_id)
	BEGIN
		SET @mensaje = 'No se puede desactivar al único administrador del sistema.';
		RETURN;
	END

	UPDATE usuarios
	SET estado_usuario = @estado_usuario,
		intentos_fallidos = 0,
		bloqueado_hasta = NULL
	WHERE usuario_id = @usuario_id;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN @estado_usuario = 1
						THEN 'Usuario activado correctamente.'
						ELSE 'Usuario desactivado correctamente.' END;
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerFotoUsuario
	@usuario_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT foto_perfil
	FROM usuarios
	WHERE usuario_id = @usuario_id;
END
GO

CREATE OR ALTER PROCEDURE sp_GuardarFotoUsuario
	@usuario_id INT,
	@foto VARBINARY(MAX) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	UPDATE usuarios
	SET foto_perfil = @foto
	WHERE usuario_id = @usuario_id;
END
GO

-- Clientes

CREATE OR ALTER FUNCTION dbo.fn_ValidarIdentificacion (@tipo VARCHAR(10), @numero VARCHAR(30))
RETURNS VARCHAR(100)
AS
BEGIN
	DECLARE @n VARCHAR(30) = LTRIM(RTRIM(ISNULL(@numero, '')));

	IF @n = ''
		RETURN 'El RTN / identidad es obligatorio.';
	IF ISNULL(@tipo, '') NOT IN ('RTN', 'Identidad')
		RETURN 'Seleccione si es RTN o identidad.';
	IF @n LIKE '%[^0-9]%'
		RETURN 'Solo puede tener números, sin guiones ni espacios.';
	IF @n NOT LIKE '%[^0]%'
		RETURN 'El número no puede ser todo ceros.';
	IF @tipo = 'Identidad' AND LEN(@n) <> 13
		RETURN 'La identidad debe tener 13 dígitos.';
	IF @tipo = 'RTN' AND LEN(@n) <> 14
		RETURN 'El RTN debe tener 14 dígitos.';

	RETURN '';
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarCliente
	@identificacion_cliente VARCHAR(30),
	@tipo_identificacion VARCHAR(10),
	@nombre_empresa VARCHAR(50),
	@nombre_cliente VARCHAR(50),
	@apellido_cliente VARCHAR(50),
	@telefono_cliente VARCHAR(50),
	@correo_cliente VARCHAR(50),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @identificacion_cliente = LTRIM(RTRIM(ISNULL(@identificacion_cliente, '')));
	SET @mensaje = dbo.fn_ValidarIdentificacion(@tipo_identificacion, @identificacion_cliente);

	IF @mensaje <> ''
		RETURN;

	IF EXISTS (SELECT 1 FROM clientes WHERE identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'Ya existe un cliente con esa identificación.';
		RETURN;
	END

	INSERT INTO clientes (identificacion_cliente, tipo_identificacion, nombre_empresa, nombre_cliente,
						  apellido_cliente, telefono_cliente, correo_cliente)
	VALUES (@identificacion_cliente, @tipo_identificacion, @nombre_empresa, @nombre_cliente,
			@apellido_cliente, @telefono_cliente, @correo_cliente);

	SET @resultado = 1;
	SET @mensaje = 'Cliente registrado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ActualizarCliente
	@cliente_id INT,
	@identificacion_cliente VARCHAR(30),
	@tipo_identificacion VARCHAR(10),
	@nombre_empresa VARCHAR(50),
	@nombre_cliente VARCHAR(50),
	@apellido_cliente VARCHAR(50),
	@telefono_cliente VARCHAR(50),
	@correo_cliente VARCHAR(50),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @anterior VARCHAR(30);
	SELECT @anterior = identificacion_cliente FROM clientes WHERE cliente_id = @cliente_id;

	IF @anterior IS NULL
	BEGIN
		SET @mensaje = 'El cliente no existe.';
		RETURN;
	END

	SET @identificacion_cliente = LTRIM(RTRIM(ISNULL(@identificacion_cliente, '')));
	SET @mensaje = dbo.fn_ValidarIdentificacion(@tipo_identificacion, @identificacion_cliente);

	IF @mensaje <> ''
		RETURN;

	IF EXISTS (SELECT 1 FROM clientes
			   WHERE identificacion_cliente = @identificacion_cliente AND cliente_id <> @cliente_id)
	BEGIN
		SET @mensaje = 'Ya existe otro cliente con esa identificación.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Las locaciones y las ordenes se actualizan solas (ON UPDATE CASCADE)
		UPDATE clientes
		SET identificacion_cliente = @identificacion_cliente,
			tipo_identificacion = @tipo_identificacion,
			nombre_empresa = @nombre_empresa,
			nombre_cliente = @nombre_cliente,
			apellido_cliente = @apellido_cliente,
			telefono_cliente = @telefono_cliente,
			correo_cliente = @correo_cliente
		WHERE cliente_id = @cliente_id;

		-- Las cotizaciones guardan la identificacion como texto
		IF @anterior <> @identificacion_cliente
			UPDATE cotizaciones
			SET identificacion_cliente = @identificacion_cliente
			WHERE identificacion_cliente = @anterior;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Cliente actualizado correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoCliente
	@identificacion_cliente VARCHAR(30),
	@estado_cliente BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM clientes WHERE identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'El cliente no existe.';
		RETURN;
	END

	UPDATE clientes
	SET estado_cliente = @estado_cliente
	WHERE identificacion_cliente = @identificacion_cliente;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN @estado_cliente = 1
						THEN 'Cliente activado correctamente.'
						ELSE 'Cliente desactivado correctamente.' END;
END
GO

CREATE OR ALTER PROCEDURE sp_BuscarClientes
	@texto VARCHAR(50) = NULL,
	@buscar_por VARCHAR(10) = NULL,
	@estado BIT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));
	SET @buscar_por = UPPER(LTRIM(RTRIM(ISNULL(@buscar_por, ''))));

	SELECT c.cliente_id, c.identificacion_cliente, c.tipo_identificacion, c.nombre_empresa, c.nombre_cliente,
		   c.apellido_cliente, c.telefono_cliente, c.correo_cliente, c.estado_cliente,
		   CASE WHEN c.estado_cliente = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM clientes c
	WHERE (@estado IS NULL OR c.estado_cliente = @estado)
	  AND (@texto = ''
		   OR (@buscar_por = 'RTN'
			   AND c.identificacion_cliente LIKE '%' + @texto + '%')
		   OR (@buscar_por = 'NOMBRE'
			   AND (c.nombre_empresa LIKE '%' + @texto + '%'
					OR c.nombre_cliente LIKE '%' + @texto + '%'
					OR c.apellido_cliente LIKE '%' + @texto + '%'
					OR ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, '') LIKE '%' + @texto + '%'))
		   OR (@buscar_por NOT IN ('RTN', 'NOMBRE')
			   AND (c.identificacion_cliente LIKE '%' + @texto + '%'
					OR c.nombre_empresa LIKE '%' + @texto + '%'
					OR c.nombre_cliente LIKE '%' + @texto + '%'
					OR c.apellido_cliente LIKE '%' + @texto + '%')))
	ORDER BY c.nombre_empresa, c.nombre_cliente, c.apellido_cliente;
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerCliente
	@identificacion_cliente VARCHAR(30)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT c.cliente_id, c.identificacion_cliente, c.tipo_identificacion, c.nombre_empresa, c.nombre_cliente,
		   c.apellido_cliente, c.telefono_cliente, c.correo_cliente, c.estado_cliente,
		   CASE WHEN c.estado_cliente = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM clientes c
	WHERE c.identificacion_cliente = @identificacion_cliente;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarOrdenesPorCliente
	@identificacion_cliente VARCHAR(30)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   s.nombre_servicio AS servicio,
		   ISNULL(o.fecha_servicio, o.fecha_solicitud) AS fecha,
		   e.nombre_estado_orden AS estado
	FROM ordenes o
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	LEFT JOIN estados_orden e ON e.estado_orden_id = o.estado_orden_id
	WHERE o.identificacion_cliente = @identificacion_cliente
	ORDER BY fecha DESC, o.orden_id DESC;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarFacturasPorCliente
	@identificacion_cliente VARCHAR(30)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT f.factura_id,
		   f.fecha_factura AS fecha,
		   f.estado_pago,
		   f.precio_facturado AS monto
	FROM facturas f
	INNER JOIN ordenes o ON o.orden_id = f.orden_id
	WHERE o.identificacion_cliente = @identificacion_cliente
	ORDER BY f.fecha_factura DESC, f.factura_id DESC;
END
GO

-- Locaciones

CREATE OR ALTER PROCEDURE sp_ListarLocacionesPorCliente
	@identificacion_cliente VARCHAR(30)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT locacion_id, nombre_locacion, direccion, tipo_locacion, identificacion_cliente
	FROM locaciones
	WHERE identificacion_cliente = @identificacion_cliente
	  AND estado_locacion = 1
	ORDER BY nombre_locacion;
END
GO

CREATE OR ALTER PROCEDURE sp_BuscarLocaciones
	@texto VARCHAR(60) = '',
	@estado BIT = NULL,
	@identificacion_cliente VARCHAR(30) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));

	SELECT l.locacion_id,
		   l.nombre_locacion,
		   l.direccion,
		   l.tipo_locacion,
		   l.identificacion_cliente,
		   COALESCE(NULLIF(c.nombre_empresa, ''),
					NULLIF(LTRIM(RTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, ''))), ''),
					l.identificacion_cliente) AS cliente,
		   l.estado_locacion,
		   CASE WHEN l.estado_locacion = 1 THEN 'Activa' ELSE 'Inactiva' END AS estado
	FROM locaciones l
	LEFT JOIN clientes c ON c.identificacion_cliente = l.identificacion_cliente
	WHERE (@texto = '' OR l.nombre_locacion LIKE '%' + @texto + '%'
		   OR l.direccion LIKE '%' + @texto + '%'
		   OR l.identificacion_cliente LIKE '%' + @texto + '%'
		   OR c.nombre_empresa LIKE '%' + @texto + '%')
	  AND (@estado IS NULL OR l.estado_locacion = @estado)
	  AND (@identificacion_cliente IS NULL OR l.identificacion_cliente = @identificacion_cliente)
	ORDER BY l.nombre_locacion;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarLocacion
	@identificacion_cliente VARCHAR(30),
	@nombre_locacion VARCHAR(60),
	@direccion VARCHAR(80),
	@tipo_locacion VARCHAR(25) = NULL,
	@locacion_id INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @locacion_id = NULL;
	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM clientes WHERE identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'El cliente de la locación no existe.';
		RETURN;
	END

	IF @nombre_locacion IS NULL OR LTRIM(RTRIM(@nombre_locacion)) = ''
	BEGIN
		SET @mensaje = 'El nombre de la locación es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM locaciones
			   WHERE identificacion_cliente = @identificacion_cliente
				 AND LTRIM(RTRIM(nombre_locacion)) = LTRIM(RTRIM(@nombre_locacion)))
	BEGIN
		SET @mensaje = 'El cliente ya tiene una locación con ese nombre.';
		RETURN;
	END

	INSERT INTO locaciones (identificacion_cliente, nombre_locacion, direccion, tipo_locacion)
	VALUES (@identificacion_cliente, @nombre_locacion, @direccion, @tipo_locacion);

	SET @locacion_id = CAST(SCOPE_IDENTITY() AS INT);
	SET @resultado = 1;
	SET @mensaje = 'Locación registrada correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ActualizarLocacion
	@locacion_id INT,
	@identificacion_cliente VARCHAR(30),
	@nombre_locacion VARCHAR(60),
	@direccion VARCHAR(80),
	@tipo_locacion VARCHAR(25) = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM locaciones WHERE locacion_id = @locacion_id)
	BEGIN
		SET @mensaje = 'La locación no existe.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM clientes WHERE identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'El cliente de la locación no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM locaciones
			   WHERE identificacion_cliente = @identificacion_cliente
				 AND LTRIM(RTRIM(nombre_locacion)) = LTRIM(RTRIM(@nombre_locacion))
				 AND locacion_id <> @locacion_id)
	BEGIN
		SET @mensaje = 'El cliente ya tiene otra locación con ese nombre.';
		RETURN;
	END

	UPDATE locaciones
	SET identificacion_cliente = @identificacion_cliente,
		nombre_locacion = @nombre_locacion,
		direccion = @direccion,
		tipo_locacion = @tipo_locacion
	WHERE locacion_id = @locacion_id;

	SET @resultado = 1;
	SET @mensaje = 'Locación actualizada correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoLocacion
	@locacion_id INT,
	@estado_locacion BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM locaciones WHERE locacion_id = @locacion_id)
	BEGIN
		SET @mensaje = 'La locación no existe.';
		RETURN;
	END

	IF @estado_locacion = 0
	AND EXISTS (SELECT 1 FROM ordenes o
				INNER JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
				WHERE o.locacion_id = @locacion_id
				  AND eo.nombre_estado_orden IN ('Pendiente', 'En proceso'))
	BEGIN
		SET @mensaje = 'No se puede desactivar: tiene órdenes pendientes o en proceso.';
		RETURN;
	END

	UPDATE locaciones
	SET estado_locacion = @estado_locacion
	WHERE locacion_id = @locacion_id;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN @estado_locacion = 1
						THEN 'Locación activada correctamente.'
						ELSE 'Locación desactivada correctamente.' END;
END
GO

-- Empleados

CREATE OR ALTER PROCEDURE sp_ListarCargos
AS
BEGIN
	SET NOCOUNT ON;
	SELECT c.cargo_id, c.nombre_cargo, ISNULL(r.nombre_rol, '') AS nombre_rol
	FROM cargos c
	LEFT JOIN roles r ON r.rol_id = c.rol_id
	ORDER BY c.nombre_cargo;
END
GO

CREATE OR ALTER PROCEDURE sp_BuscarEmpleados
	@texto VARCHAR(50) = '',
	@buscar_por VARCHAR(20) = '',
	@estado BIT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));
	SET @buscar_por = UPPER(LTRIM(RTRIM(ISNULL(@buscar_por, ''))));

	SELECT e.empleado_id, e.cargo_id, c.nombre_cargo,
		   e.nombre_empleado, e.apellido_empleado,
		   e.nombre_empleado + ' ' + e.apellido_empleado AS nombre_completo,
		   e.identidad, e.telefono_empleado, e.correo_empleado,
		   u.usuario, e.estado_empleado,
		   CASE WHEN e.estado_empleado = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM empleados e
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	LEFT JOIN usuarios u ON u.empleado_id = e.empleado_id
	WHERE (@estado IS NULL OR e.estado_empleado = @estado)
	  AND (@texto = ''
		   OR (@buscar_por = 'NOMBRE' AND (e.nombre_empleado + ' ' + e.apellido_empleado) LIKE '%' + @texto + '%')
		   OR (@buscar_por = 'IDENTIDAD' AND e.identidad LIKE '%' + @texto + '%')
		   OR (@buscar_por = 'CARGO' AND c.nombre_cargo LIKE '%' + @texto + '%')
		   OR (@buscar_por = ''
			   AND ((e.nombre_empleado + ' ' + e.apellido_empleado) LIKE '%' + @texto + '%'
				 OR e.identidad LIKE '%' + @texto + '%'
				 OR c.nombre_cargo LIKE '%' + @texto + '%'
				 OR e.correo_empleado LIKE '%' + @texto + '%'
				 OR u.usuario LIKE '%' + @texto + '%')))
	ORDER BY e.nombre_empleado, e.apellido_empleado;
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerEmpleado
	@empleado_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT e.empleado_id, e.cargo_id, c.nombre_cargo,
		   e.nombre_empleado, e.apellido_empleado, e.identidad,
		   e.telefono_empleado, e.correo_empleado,
		   u.usuario_id, u.usuario, e.estado_empleado,
		   CASE WHEN e.estado_empleado = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM empleados e
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	LEFT JOIN usuarios u ON u.empleado_id = e.empleado_id
	WHERE e.empleado_id = @empleado_id;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarEmpleado
	@cargo_id INT,
	@nombre_empleado VARCHAR(30),
	@apellido_empleado VARCHAR(30),
	@identidad VARCHAR(30),
	@telefono_empleado VARCHAR(50) = NULL,
	@correo_empleado VARCHAR(50) = NULL,
	@empleado_id INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @empleado_id = NULL;
	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM cargos WHERE cargo_id = @cargo_id)
	BEGIN
		SET @mensaje = 'El cargo seleccionado no existe.';
		RETURN;
	END

	SET @identidad = REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(@identidad, ''))), '-', ''), ' ', '');

	IF @identidad LIKE '%[^0-9]%' OR LEN(@identidad) <> 13
	BEGIN
		SET @mensaje = 'La identidad debe tener 13 dígitos, sin guiones.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM empleados WHERE identidad = @identidad)
	BEGIN
		SET @mensaje = 'Ya existe un empleado con esa identidad.';
		RETURN;
	END

	INSERT INTO empleados (cargo_id, nombre_empleado, apellido_empleado, identidad,
						   telefono_empleado, correo_empleado)
	VALUES (@cargo_id, @nombre_empleado, @apellido_empleado, @identidad,
			NULLIF(@telefono_empleado, ''), NULLIF(@correo_empleado, ''));

	SET @empleado_id = CAST(SCOPE_IDENTITY() AS INT);
	SET @resultado = 1;
	SET @mensaje = 'Empleado registrado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ActualizarEmpleado
	@empleado_id INT,
	@cargo_id INT,
	@nombre_empleado VARCHAR(30),
	@apellido_empleado VARCHAR(30),
	@identidad VARCHAR(30),
	@telefono_empleado VARCHAR(50) = NULL,
	@correo_empleado VARCHAR(50) = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM empleados WHERE empleado_id = @empleado_id)
	BEGIN
		SET @mensaje = 'El empleado no existe.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM cargos WHERE cargo_id = @cargo_id)
	BEGIN
		SET @mensaje = 'El cargo seleccionado no existe.';
		RETURN;
	END

	SET @identidad = REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(@identidad, ''))), '-', ''), ' ', '');

	IF @identidad LIKE '%[^0-9]%' OR LEN(@identidad) <> 13
	BEGIN
		SET @mensaje = 'La identidad debe tener 13 dígitos, sin guiones.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM empleados WHERE identidad = @identidad AND empleado_id <> @empleado_id)
	BEGIN
		SET @mensaje = 'Ya existe otro empleado con esa identidad.';
		RETURN;
	END

	-- No se puede cambiar el cargo del unico administrador activo (el sistema se quedaria sin quien gestione usuarios)
	DECLARE @rol_actual VARCHAR(50) = (SELECT r.nombre_rol FROM empleados e
									   INNER JOIN cargos c ON c.cargo_id = e.cargo_id
									   INNER JOIN roles r ON r.rol_id = c.rol_id
									   WHERE e.empleado_id = @empleado_id);
	DECLARE @rol_nuevo VARCHAR(50) = (SELECT r.nombre_rol FROM cargos c
									  INNER JOIN roles r ON r.rol_id = c.rol_id
									  WHERE c.cargo_id = @cargo_id);

	IF @rol_actual = 'Usuario Avanzado' AND ISNULL(@rol_nuevo, '') <> 'Usuario Avanzado'
	AND EXISTS (SELECT 1 FROM usuarios WHERE empleado_id = @empleado_id AND estado_usuario = 1)
	AND NOT EXISTS (SELECT 1 FROM usuarios u
					INNER JOIN empleados e2 ON e2.empleado_id = u.empleado_id
					INNER JOIN cargos c2 ON c2.cargo_id = e2.cargo_id
					INNER JOIN roles r2 ON r2.rol_id = c2.rol_id
					WHERE r2.nombre_rol = 'Usuario Avanzado' AND u.estado_usuario = 1
					  AND u.empleado_id <> @empleado_id)
	BEGIN
		SET @mensaje = 'No se puede cambiar el cargo del único administrador del sistema.';
		RETURN;
	END

	UPDATE empleados
	SET cargo_id = @cargo_id,
		nombre_empleado = @nombre_empleado,
		apellido_empleado = @apellido_empleado,
		identidad = @identidad,
		telefono_empleado = NULLIF(@telefono_empleado, ''),
		correo_empleado = NULLIF(@correo_empleado, '')
	WHERE empleado_id = @empleado_id;

	-- Si cambió el cargo, el usuario del empleado toma el rol del nuevo cargo
	-- Si el nuevo cargo no tiene rol (por ejemplo Operario), la cuenta se desactiva porque ya no puede entrar
	UPDATE u
	SET u.rol_id = c.rol_id,
		u.estado_usuario = CASE WHEN c.rol_id IS NULL THEN 0 ELSE u.estado_usuario END
	FROM usuarios u
	INNER JOIN cargos c ON c.cargo_id = @cargo_id
	WHERE u.empleado_id = @empleado_id;

	SET @resultado = 1;
	SET @mensaje = 'Empleado actualizado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoEmpleado
	@empleado_id INT,
	@estado_empleado BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM empleados WHERE empleado_id = @empleado_id)
	BEGIN
		SET @mensaje = 'El empleado no existe.';
		RETURN;
	END

	-- No se puede desactivar al empleado que es el unico administrador activo
	IF @estado_empleado = 0
	AND EXISTS (SELECT 1 FROM usuarios u INNER JOIN roles r ON r.rol_id = u.rol_id
				WHERE u.empleado_id = @empleado_id AND r.nombre_rol = 'Usuario Avanzado' AND u.estado_usuario = 1)
	AND NOT EXISTS (SELECT 1 FROM usuarios u
					INNER JOIN roles r ON r.rol_id = u.rol_id
					INNER JOIN empleados e ON e.empleado_id = u.empleado_id
					WHERE r.nombre_rol = 'Usuario Avanzado' AND u.estado_usuario = 1
					  AND e.estado_empleado = 1 AND u.empleado_id <> @empleado_id)
	BEGIN
		SET @mensaje = 'No se puede desactivar al único administrador del sistema.';
		RETURN;
	END

	UPDATE empleados SET estado_empleado = @estado_empleado WHERE empleado_id = @empleado_id;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN @estado_empleado = 1 THEN 'Empleado activado correctamente.'
						ELSE 'Empleado desactivado correctamente.' END;
END
GO

CREATE OR ALTER PROCEDURE sp_AsistenciasPorEmpleado
	@empleado_id INT,
	@desde DATE,
	@hasta DATE
AS
BEGIN
	SET NOCOUNT ON;

	SELECT CONVERT(VARCHAR(10), a.fecha_asistencia, 103) AS fecha_asistencia,
		   CONVERT(VARCHAR(5), a.hora_entrada, 108) AS hora_entrada,
		   CONVERT(VARCHAR(5), a.hora_salida, 108) AS hora_salida,
		   CASE WHEN a.hora_entrada IS NOT NULL AND a.hora_salida IS NOT NULL
				THEN CAST(DATEDIFF(MINUTE, a.hora_entrada, a.hora_salida) / 60.0 AS DECIMAL(6, 2))
				ELSE 0 END AS horas
	FROM asistencias a
	WHERE a.empleado_id = @empleado_id
	  AND a.fecha_asistencia BETWEEN @desde AND @hasta
	ORDER BY a.fecha_asistencia;
END
GO

-- Importación de asistencia desde un CSV: primero se revisa cada fila (sin guardar nada) y después se guarda todo o nada.
CREATE OR ALTER PROCEDURE sp_ValidarImportacionAsistencia
	@filas dbo.tipo_asistencia_importar READONLY
AS
BEGIN
	SET NOCOUNT ON;

	SELECT f.fila,
		   ISNULL(e.nombre_empleado + ' ' + e.apellido_empleado, '') AS empleado,
		   CAST(CASE WHEN e.empleado_id IS NULL THEN 'No existe un empleado con esa identidad.'
					 WHEN e.estado_empleado = 0 THEN 'El empleado esta inactivo.'
					 WHEN f.fecha > CAST(GETDATE() AS DATE) THEN 'La fecha no puede ser futura.'
					 WHEN f.hora_salida <= f.hora_entrada THEN 'La salida debe ser despues de la entrada.'
					 WHEN EXISTS (SELECT 1 FROM @filas g WHERE g.identidad = f.identidad AND g.fecha = f.fecha AND g.fila < f.fila)
						  THEN 'Esa persona ya aparece ese dia en el archivo.'
					 WHEN EXISTS (SELECT 1 FROM asistencias a WHERE a.empleado_id = e.empleado_id AND a.fecha_asistencia = f.fecha)
						  THEN 'Ya hay una asistencia registrada ese dia.'
					 ELSE '' END AS VARCHAR(100)) AS problema
	FROM @filas f
	LEFT JOIN empleados e ON e.identidad = f.identidad
	ORDER BY f.fila;
END
GO

CREATE OR ALTER PROCEDURE sp_ImportarAsistencia
	@filas dbo.tipo_asistencia_importar READONLY,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM @filas)
	BEGIN
		SET @mensaje = 'El archivo no tiene filas para importar.';
		RETURN;
	END

	CREATE TABLE #revision (fila INT, empleado VARCHAR(100), problema VARCHAR(100));
	INSERT INTO #revision EXEC sp_ValidarImportacionAsistencia @filas;

	DECLARE @fila INT = NULL;
	DECLARE @problema VARCHAR(100) = '';

	SELECT TOP 1 @fila = fila, @problema = problema FROM #revision WHERE problema <> '' ORDER BY fila;

	IF @fila IS NOT NULL
	BEGIN
		SET @mensaje = LEFT('Fila ' + CAST(@fila AS VARCHAR(10)) + ': ' + @problema, 100);
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Se vuelve a revisar con bloqueo para que dos importaciones a la vez no dupliquen días
		IF EXISTS (SELECT 1 FROM asistencias a WITH (UPDLOCK, HOLDLOCK)
				   INNER JOIN empleados e ON e.empleado_id = a.empleado_id
				   INNER JOIN @filas f ON f.identidad = e.identidad AND f.fecha = a.fecha_asistencia)
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'Ya hay asistencia registrada para algunos de esos días. Revise el archivo.';
			RETURN;
		END

		INSERT INTO asistencias (empleado_id, fecha_asistencia, hora_entrada, hora_salida)
		SELECT e.empleado_id, f.fecha, f.hora_entrada, f.hora_salida
		FROM @filas f
		INNER JOIN empleados e ON e.identidad = f.identidad;

		DECLARE @cantidad INT = @@ROWCOUNT;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Se importaron ' + CAST(@cantidad AS VARCHAR(10)) + ' registros de asistencia.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT('No se pudo importar: ' + ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_OrdenesPorEmpleado
	@empleado_id INT,
	@desde DATE,
	@hasta DATE
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   COALESCE(NULLIF(c.nombre_empresa, ''),
					NULLIF(LTRIM(RTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, ''))), ''),
					o.identificacion_cliente) AS cliente,
		   s.nombre_servicio,
		   CONVERT(VARCHAR(10), o.fecha_servicio, 103) AS fecha_servicio,
		   oe.turno, oe.piso_area
	FROM ordenes o
	LEFT JOIN orden_empleados oe ON oe.orden_id = o.orden_id AND oe.empleado_id = @empleado_id
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	WHERE (oe.empleado_id IS NOT NULL OR o.supervisor_id = @empleado_id)
	  AND o.fecha_servicio BETWEEN @desde AND @hasta
	ORDER BY o.fecha_servicio, o.orden_id;
END
GO

-- Mi trabajo (órdenes del empleado)

CREATE OR ALTER PROCEDURE sp_MisOrdenes
	@empleado_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   COALESCE(NULLIF(c.nombre_empresa, ''),
					NULLIF(LTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, '')), ''),
					o.identificacion_cliente) AS cliente,
		   ISNULL(s.nombre_servicio, 'Sin servicio') AS nombre_servicio,
		   COALESCE(o.fecha_servicio, o.fecha_solicitud) AS fecha,
		   ISNULL(eo.nombre_estado_orden, 'Sin estado') AS estado
	FROM ordenes o
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE o.supervisor_id = @empleado_id
	   OR EXISTS (SELECT 1 FROM orden_empleados oe WHERE oe.orden_id = o.orden_id AND oe.empleado_id = @empleado_id)
	ORDER BY COALESCE(o.fecha_servicio, o.fecha_solicitud) DESC, o.orden_id;
END
GO

CREATE OR ALTER PROCEDURE sp_DetalleMiOrden
	@orden_id VARCHAR(50),
	@empleado_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   COALESCE(NULLIF(c.nombre_empresa, ''),
					NULLIF(LTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, '')), ''),
					o.identificacion_cliente) AS cliente,
		   ISNULL(s.nombre_servicio, '') AS servicio,
		   o.fecha_solicitud,
		   o.fecha_servicio,
		   ISNULL(eo.nombre_estado_orden, 'Sin estado') AS estado,
		   ISNULL(l.nombre_locacion, '') AS locacion,
		   ISNULL(l.direccion, '') AS direccion,
		   CASE WHEN v.vehiculo_id IS NULL THEN ''
				ELSE ISNULL(v.placa, '') + ' - ' + ISNULL(v.marca_vehiculo, '') + ' ' + ISNULL(v.modelo_vehiculo, '')
		   END AS vehiculo,
		   LTRIM(ISNULL(sup.nombre_empleado, '') + ' ' + ISNULL(sup.apellido_empleado, '')) AS supervisor,
		   ISNULL(oe.turno, '') AS turno,
		   ISNULL(oe.piso_area, '') AS piso_area,
		   ISNULL(o.observacion, '') AS observacion
	FROM ordenes o
	LEFT JOIN orden_empleados oe ON oe.orden_id = o.orden_id AND oe.empleado_id = @empleado_id
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	LEFT JOIN locaciones l ON l.locacion_id = o.locacion_id
	LEFT JOIN vehiculos v ON v.vehiculo_id = o.vehiculo_id
	LEFT JOIN empleados sup ON sup.empleado_id = o.supervisor_id
	WHERE o.orden_id = @orden_id
	  AND (oe.empleado_id IS NOT NULL OR o.supervisor_id = @empleado_id);
END
GO

CREATE OR ALTER PROCEDURE sp_ListasMiOrden
	@orden_id VARCHAR(50),
	@empleado_id INT
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM orden_empleados WHERE orden_id = @orden_id AND empleado_id = @empleado_id)
	AND NOT EXISTS (SELECT 1 FROM ordenes WHERE orden_id = @orden_id AND supervisor_id = @empleado_id)
		RETURN;

	SELECT 1 AS orden,
		   'Equipo de trabajo' AS seccion,
		   LTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')) AS titulo,
		   ISNULL(cg.nombre_cargo, '')
			 + CASE WHEN ISNULL(oe.turno, '') = '' THEN '' ELSE ' - Turno: ' + oe.turno END
			 + CASE WHEN ISNULL(oe.piso_area, '') = '' THEN '' ELSE ' - ' + oe.piso_area END AS detalle
	FROM orden_empleados oe
	INNER JOIN empleados e ON e.empleado_id = oe.empleado_id
	LEFT JOIN cargos cg ON cg.cargo_id = e.cargo_id
	WHERE oe.orden_id = @orden_id
	  AND oe.empleado_id <> @empleado_id

	UNION ALL

	SELECT 2,
		   'Actividades',
		   ISNULL(a.descripcion, ''),
		   CASE WHEN ISNULL(a.frecuencia, '') = '' THEN '' ELSE a.frecuencia + ' - ' END
			 + CASE WHEN oa.estado = 1 THEN 'Realizada' ELSE 'Pendiente' END
	FROM orden_actividades oa
	INNER JOIN actividades a ON a.actividad_id = oa.actividad_id
	WHERE oa.orden_id = @orden_id

	UNION ALL

	SELECT 3,
		   'Equipos asignados',
		   ISNULL(q.nombre_equipo, ''),
		   LTRIM(ISNULL(q.marca_equipo, '') + ' ' + ISNULL(q.modelo_equipo, ''))
			 + CASE WHEN oq.devuelto = 1 THEN ' - Devuelto' ELSE ' - En uso' END
	FROM orden_equipos oq
	INNER JOIN equipos q ON q.equipo_id = oq.equipo_id
	WHERE oq.orden_id = @orden_id

	UNION ALL

	SELECT 4,
		   'Productos',
		   ISNULL(p.nombre_producto, ''),
		   'Cantidad: ' + CAST(ISNULL(op.cantidad, 0) AS VARCHAR(10))
	FROM orden_productos op
	INNER JOIN productos p ON p.producto_id = op.producto_id
	WHERE op.orden_id = @orden_id

	ORDER BY orden, titulo;
END
GO

-- Vehículos

CREATE OR ALTER PROCEDURE sp_InsertarVehiculo
	@placa VARCHAR(15),
	@marca_vehiculo VARCHAR(20),
	@modelo_vehiculo VARCHAR(25),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @placa = UPPER(LTRIM(RTRIM(ISNULL(@placa, ''))));

	IF @placa = ''
	BEGIN
		SET @mensaje = 'La placa es obligatoria.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM vehiculos WHERE placa = @placa)
	BEGIN
		SET @mensaje = 'Ya existe un vehículo con esa placa.';
		RETURN;
	END

	INSERT INTO vehiculos (placa, marca_vehiculo, modelo_vehiculo)
	VALUES (@placa, @marca_vehiculo, @modelo_vehiculo);

	SET @resultado = 1;
	SET @mensaje = 'Vehículo registrado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ActualizarVehiculo
	@vehiculo_id INT,
	@placa VARCHAR(15),
	@marca_vehiculo VARCHAR(20),
	@modelo_vehiculo VARCHAR(25),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @placa = UPPER(LTRIM(RTRIM(ISNULL(@placa, ''))));

	IF NOT EXISTS (SELECT 1 FROM vehiculos WHERE vehiculo_id = @vehiculo_id)
	BEGIN
		SET @mensaje = 'El vehículo no existe.';
		RETURN;
	END

	IF @placa = ''
	BEGIN
		SET @mensaje = 'La placa es obligatoria.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM vehiculos WHERE placa = @placa AND vehiculo_id <> @vehiculo_id)
	BEGIN
		SET @mensaje = 'Ya existe otro vehículo con esa placa.';
		RETURN;
	END

	UPDATE vehiculos
	SET placa = @placa,
		marca_vehiculo = @marca_vehiculo,
		modelo_vehiculo = @modelo_vehiculo
	WHERE vehiculo_id = @vehiculo_id;

	SET @resultado = 1;
	SET @mensaje = 'Vehículo actualizado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoVehiculo
	@vehiculo_id INT,
	@estado_vehiculo BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM vehiculos WHERE vehiculo_id = @vehiculo_id)
	BEGIN
		SET @mensaje = 'El vehículo no existe.';
		RETURN;
	END

	IF @estado_vehiculo = 0
	AND EXISTS (SELECT 1 FROM ordenes o
				INNER JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
				WHERE o.vehiculo_id = @vehiculo_id AND eo.nombre_estado_orden = 'En proceso')
	BEGIN
		SET @mensaje = 'No se puede desactivar: el vehículo está en una orden en proceso.';
		RETURN;
	END

	UPDATE vehiculos
	SET estado_vehiculo = @estado_vehiculo
	WHERE vehiculo_id = @vehiculo_id;

	SET @resultado = 1;
	SET @mensaje = CASE WHEN @estado_vehiculo = 1
						THEN 'Vehículo activado correctamente.'
						ELSE 'Vehículo desactivado correctamente.' END;
END
GO

CREATE OR ALTER PROCEDURE sp_BuscarVehiculos
	@texto VARCHAR(50) = NULL,
	@estado BIT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));

	SELECT v.vehiculo_id, v.placa, v.marca_vehiculo, v.modelo_vehiculo, v.estado_vehiculo,
		   CASE WHEN v.estado_vehiculo = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM vehiculos v
	WHERE (@estado IS NULL OR v.estado_vehiculo = @estado)
	  AND (@texto = ''
		   OR v.placa LIKE '%' + @texto + '%'
		   OR v.marca_vehiculo LIKE '%' + @texto + '%'
		   OR v.modelo_vehiculo LIKE '%' + @texto + '%')
	ORDER BY v.placa;
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerVehiculo
	@vehiculo_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT v.vehiculo_id, v.placa, v.marca_vehiculo, v.modelo_vehiculo, v.estado_vehiculo,
		   CASE WHEN v.estado_vehiculo = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado
	FROM vehiculos v
	WHERE v.vehiculo_id = @vehiculo_id;
END
GO

-- Órdenes

CREATE OR ALTER PROCEDURE sp_ListarEstadosOrden
AS
BEGIN
	SET NOCOUNT ON;

	SELECT estado_orden_id, nombre_estado_orden
	FROM estados_orden
	ORDER BY estado_orden_id;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarServicios
AS
BEGIN
	SET NOCOUNT ON;

	SELECT servicio_id, nombre_servicio
	FROM servicios
	ORDER BY nombre_servicio;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarActividades
AS
BEGIN
	SET NOCOUNT ON;

	SELECT a.actividad_id,
		   ISNULL(sa.servicio_id, 0) AS servicio_id,
		   ISNULL(a.descripcion, '') +
		   CASE WHEN ISNULL(a.frecuencia, '') = '' THEN '' ELSE ' (' + a.frecuencia + ')' END AS texto,
		   ISNULL(a.descripcion, '') AS nombre,
		   ISNULL(a.unidad, 'unidad') AS unidad
	FROM actividades a
	LEFT JOIN servicio_actividades sa ON sa.actividad_id = a.actividad_id
	ORDER BY a.descripcion;
END
GO

-- Un empleado (o supervisor) que esta en una orden "En proceso" no se puede asignar a otra.
CREATE OR ALTER FUNCTION dbo.fn_EmpleadoEnProceso (@empleado_id INT, @orden_excluir VARCHAR(50))
RETURNS BIT
AS
BEGIN
	IF EXISTS (SELECT 1
			   FROM ordenes o
			   INNER JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
			   WHERE eo.nombre_estado_orden = 'En proceso'
				 AND o.orden_id <> ISNULL(@orden_excluir, '')
				 AND (o.supervisor_id = @empleado_id
					  OR EXISTS (SELECT 1 FROM orden_empleados oe
								 WHERE oe.orden_id = o.orden_id AND oe.empleado_id = @empleado_id)))
		RETURN 1;

	RETURN 0;
END
GO

-- Empleados que pueden supervisar una orden: activos, libres y con cargo de rol Medio o Avanzado.
CREATE OR ALTER PROCEDURE sp_ListarSupervisoresOrden
AS
BEGIN
	SET NOCOUNT ON;

	SELECT e.empleado_id,
		   LTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')) AS nombre_completo
	FROM empleados e
	INNER JOIN cargos ca ON ca.cargo_id = e.cargo_id
	INNER JOIN roles r ON r.rol_id = ca.rol_id
	WHERE e.estado_empleado = 1
	  AND r.nombre_rol IN ('Usuario Medio', 'Usuario Avanzado')
	  AND dbo.fn_EmpleadoEnProceso(e.empleado_id, '') = 0
	ORDER BY e.nombre_empleado, e.apellido_empleado;
END
GO

-- Personal que se puede asignar a una orden: activos y de cargo operativo (los supervisores y administradores no salen).
-- ocupado = 1 si ya esta en una orden "En proceso": se puede dejar en una orden Pendiente, pero no pasarla a "En proceso".
CREATE OR ALTER PROCEDURE sp_ListarEmpleadosOrden
AS
BEGIN
	SET NOCOUNT ON;

	SELECT e.empleado_id,
		   LTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')) AS nombre_completo,
		   CAST(dbo.fn_EmpleadoEnProceso(e.empleado_id, '') AS INT) AS ocupado
	FROM empleados e
	INNER JOIN cargos ca ON ca.cargo_id = e.cargo_id
	LEFT JOIN roles r ON r.rol_id = ca.rol_id
	WHERE e.estado_empleado = 1
	  AND ISNULL(r.nombre_rol, '') NOT IN ('Usuario Medio', 'Usuario Avanzado')
	ORDER BY e.nombre_empleado, e.apellido_empleado;
END
GO

-- Costeo de actividades
-- Precio = (mano de obra + insumos + equipo + transporte + supervision) + gastos administrativos,
-- dividido entre (1 - margen). El ISV se suma al total del documento.
-- Los valores (salario minimo, cargas, margen, etc.) estan en la tabla PARAMETROS_COSTEO.

CREATE OR ALTER FUNCTION dbo.fn_CotizarLineas (@lineas dbo.tipo_lista_medidas READONLY)
RETURNS TABLE
AS
RETURN
(
	WITH par AS
	(
		SELECT CAST(MAX(CASE WHEN clave = 'SALARIO_MINIMO' THEN valor END) AS FLOAT) AS salario,
			   CAST(MAX(CASE WHEN clave = 'CARGAS_SOCIALES' THEN valor END) AS FLOAT) AS cargas,
			   CAST(MAX(CASE WHEN clave = 'HORAS_MES' THEN valor END) AS FLOAT) AS horas_mes,
			   CAST(MAX(CASE WHEN clave = 'FACTOR_SUPERVISOR' THEN valor END) AS FLOAT) AS factor_sup,
			   CAST(MAX(CASE WHEN clave = 'CUADRILLAS_POR_SUPERVISOR' THEN valor END) AS FLOAT) AS cuadrillas,
			   CAST(MAX(CASE WHEN clave = 'LITROS_GASOLINA_VIAJE' THEN valor END) AS FLOAT)
			   * CAST(MAX(CASE WHEN clave = 'PRECIO_LITRO_GASOLINA' THEN valor END) AS FLOAT) AS transporte,
			   CAST(MAX(CASE WHEN clave = 'VIDA_UTIL_EQUIPO_MESES' THEN valor END) AS FLOAT) AS vida_util,
			   CAST(MAX(CASE WHEN clave = 'MANTENIMIENTO_EQUIPO_MENSUAL' THEN valor END) AS FLOAT) AS mantenimiento,
			   CAST(MAX(CASE WHEN clave = 'GASTOS_ADMINISTRATIVOS' THEN valor END) AS FLOAT) AS admin,
			   CAST(MAX(CASE WHEN clave = 'MARGEN_UTILIDAD' THEN valor END) AS FLOAT) AS margen
		FROM parametros_costeo
	),
	pedido AS
	(
		SELECT actividad_id, SUM(medida) AS medida
		FROM @lineas
		GROUP BY actividad_id
	),
	base AS
	(
		SELECT a.actividad_id,
			   a.descripcion,
			   ISNULL(a.unidad, 'unidad') AS unidad,
			   CAST(l.medida AS FLOAT) AS medida,
			   CAST(a.rendimiento AS FLOAT) AS rendimiento,
			   CAST(ISNULL(a.precio, 0) AS FLOAT) AS precio_fijo,
			   ISNULL(r.cantidad_personas, 1) AS cantidad_personas
		FROM pedido l
		INNER JOIN actividades a ON a.actividad_id = l.actividad_id
		OUTER APPLY (SELECT TOP 1 ar.cantidad_personas
					 FROM actividad_rangos ar
					 WHERE ar.actividad_id = a.actividad_id AND ar.desde <= l.medida
					 ORDER BY ar.desde DESC) r
	),
	horas AS
	(
		SELECT b.*,
			   CASE WHEN ISNULL(b.rendimiento, 0) > 0
					THEN b.medida / (b.rendimiento * b.cantidad_personas) ELSE 0 END AS horas_trabajo
		FROM base b
	),
	costos AS
	(
		SELECT h.*,
			   CASE WHEN ISNULL(h.rendimiento, 0) > 0
					THEN h.medida / h.rendimiento * (p.salario * (1 + p.cargas) / p.horas_mes)
					ELSE 0 END AS mano_obra,
			   h.medida * CAST(ISNULL((SELECT SUM(ap.cantidad_por_unidad * ISNULL(pr.precio, 0))
									   FROM actividad_productos ap
									   OUTER APPLY (SELECT TOP 1 cp.precio_unitario AS precio
													FROM compras_productos cp
													WHERE cp.producto_id = ap.producto_id
													ORDER BY cp.compra_producto_id DESC) pr
									   WHERE ap.actividad_id = h.actividad_id), 0) AS FLOAT) AS insumos,
			   h.horas_trabajo * CAST(ISNULL((SELECT SUM(eq.precio)
											 FROM actividad_equipos ae
											 CROSS APPLY (SELECT AVG(ce.precio_unitario) AS precio
														  FROM compras_equipos ce
														  INNER JOIN equipos e ON e.equipo_id = ce.equipo_id
														  WHERE e.nombre_equipo = ae.nombre_equipo) eq
											 WHERE ae.actividad_id = h.actividad_id), 0) AS FLOAT)
			   * (1 / p.vida_util + p.mantenimiento) / p.horas_mes AS equipo,
			   h.horas_trabajo * (p.salario * p.factor_sup * (1 + p.cargas) / p.horas_mes) / p.cuadrillas AS supervision,
			   CASE WHEN SUM(h.horas_trabajo) OVER () > 0
					THEN p.transporte * h.horas_trabajo / SUM(h.horas_trabajo) OVER ()
					ELSE p.transporte / COUNT(*) OVER () END AS transporte,
			   p.admin, p.margen
		FROM horas h
		CROSS JOIN par p
	),
	total AS
	(
		SELECT c.*,
			   c.mano_obra + c.insumos + c.equipo + c.transporte + c.supervision AS directo
		FROM costos c
	)
	SELECT t.actividad_id,
		   LEFT(t.descripcion + ' (' +
				CASE WHEN t.medida = FLOOR(t.medida)
					 THEN CAST(CAST(t.medida AS BIGINT) AS VARCHAR(20))
					 ELSE CAST(CAST(t.medida AS DECIMAL(12, 2)) AS VARCHAR(20)) END +
				' ' + t.unidad + ')', 150) AS concepto,
		   t.descripcion,
		   t.unidad,
		   CAST(t.medida AS DECIMAL(12, 2)) AS medida,
		   t.cantidad_personas,
		   CAST(t.horas_trabajo AS DECIMAL(12, 2)) AS horas,
		   CAST(t.mano_obra AS DECIMAL(12, 2)) AS mano_obra,
		   CAST(t.insumos AS DECIMAL(12, 2)) AS insumos,
		   CAST(t.equipo AS DECIMAL(12, 2)) AS equipo,
		   CAST(t.transporte AS DECIMAL(12, 2)) AS transporte,
		   CAST(t.supervision AS DECIMAL(12, 2)) AS supervision,
		   CAST(t.directo * t.admin AS DECIMAL(12, 2)) AS gastos_admin,
		   CAST(t.directo * (1 + t.admin) AS DECIMAL(12, 2)) AS costo_total,
		   CAST(CASE WHEN ISNULL(t.rendimiento, 0) > 0
					 THEN t.directo * (1 + t.admin) / (1 - t.margen)
					 ELSE t.precio_fijo * t.medida END AS DECIMAL(12, 2)) AS precio
	FROM total t
);
GO

CREATE OR ALTER PROCEDURE sp_CotizarLineas
	@lineas dbo.tipo_lista_medidas READONLY
AS
BEGIN
	SET NOCOUNT ON;

	SELECT actividad_id, concepto, unidad, medida, cantidad_personas, horas,
		   mano_obra, insumos, equipo, transporte, supervision, gastos_admin, costo_total, precio
	FROM dbo.fn_CotizarLineas(@lineas)
	ORDER BY actividad_id;
END
GO

-- Lo que necesita una cotizacion: productos (cantidad redondeada hacia arriba) y un equipo de cada tipo.
CREATE OR ALTER FUNCTION dbo.fn_NecesidadesCotizacion (@cotizacion_id VARCHAR(50))
RETURNS TABLE
AS
RETURN
(
	SELECT 'P' AS tipo,
		   p.producto_id,
		   p.nombre_producto AS nombre,
		   CAST(CEILING(SUM(d.medida * ap.cantidad_por_unidad)) AS INT) AS cantidad
	FROM detalles_cotizacion d
	INNER JOIN actividad_productos ap ON ap.actividad_id = d.actividad_id
	INNER JOIN productos p ON p.producto_id = ap.producto_id
	WHERE d.cotizacion_id = @cotizacion_id
	GROUP BY p.producto_id, p.nombre_producto

	UNION ALL

	SELECT 'E', NULL, ae.nombre_equipo, 1
	FROM detalles_cotizacion d
	INNER JOIN actividad_equipos ae ON ae.actividad_id = d.actividad_id
	WHERE d.cotizacion_id = @cotizacion_id
	GROUP BY ae.nombre_equipo
);
GO

CREATE OR ALTER PROCEDURE sp_ResumenCotizacion
	@cotizacion_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT 'Personas' AS tipo,
		   'Empleados necesarios' AS nombre,
		   ISNULL(MAX(d.cantidad_personas), 0) AS cantidad,
		   (SELECT COUNT(1) FROM empleados e
			INNER JOIN cargos ca ON ca.cargo_id = e.cargo_id
			LEFT JOIN roles r ON r.rol_id = ca.rol_id
			WHERE e.estado_empleado = 1
			  AND ISNULL(r.nombre_rol, '') NOT IN ('Usuario Medio', 'Usuario Avanzado')
			  AND dbo.fn_EmpleadoEnProceso(e.empleado_id, '') = 0) AS disponible
	FROM detalles_cotizacion d
	WHERE d.cotizacion_id = @cotizacion_id

	UNION ALL

	SELECT 'Producto', n.nombre, n.cantidad, ISNULL(p.stock, 0)
	FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id) n
	INNER JOIN productos p ON p.producto_id = n.producto_id
	WHERE n.tipo = 'P'

	UNION ALL

	SELECT 'Equipo', n.nombre, n.cantidad,
		   (SELECT COUNT(1) FROM equipos e
			INNER JOIN estados_equipo ee ON ee.estado_equipo_id = e.estado_equipo_id
			WHERE e.nombre_equipo = n.nombre AND ee.nombre_estado_equipo = 'Disponible'
			  AND NOT EXISTS (SELECT 1 FROM orden_equipos oe
							  WHERE oe.equipo_id = e.equipo_id AND ISNULL(oe.devuelto, 0) = 0))
	FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id) n
	WHERE n.tipo = 'E';
END
GO

-- @usuario_id NULL = todas (administrador); con valor = solo las que hizo ese usuario.
CREATE OR ALTER PROCEDURE sp_ListarCotizacionesOrden
	@texto VARCHAR(50) = '',
	@identificacion_cliente VARCHAR(30) = '',
	@usuario_id INT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));
	SET @identificacion_cliente = LTRIM(RTRIM(ISNULL(@identificacion_cliente, '')));

	SELECT q.cotizacion_id,
		   q.fecha_cotizacion,
		   q.valida_hasta,
		   ISNULL(q.identificacion_cliente, '') AS identificacion_cliente,
		   COALESCE(NULLIF(q.nombre_empresa, ''),
					LTRIM(ISNULL(q.nombre_cliente, '') + ' ' + ISNULL(q.apellido_cliente, ''))) AS cliente,
		   q.locacion_id,
		   ISNULL(q.observacion, '') AS observacion,
		   q.precio_cotizado,
		   CASE WHEN c.identificacion_cliente IS NULL THEN 'Cliente no registrado'
				WHEN c.estado_cliente = 0 THEN 'Cliente inactivo'
				WHEN q.valida_hasta < CAST(GETDATE() AS DATE) THEN 'Vencida'
				WHEN q.servicio_id IS NULL OR NOT EXISTS (SELECT 1 FROM detalles_cotizacion d
														  WHERE d.cotizacion_id = q.cotizacion_id
															AND d.actividad_id IS NOT NULL) THEN 'Sin actividades'
				ELSE 'Disponible' END AS estado,
		   CASE WHEN c.identificacion_cliente IS NULL
				THEN 'El cliente de esta cotización no está registrado. Regístrelo en Clientes antes de crear la orden.'
				WHEN c.estado_cliente = 0
				THEN 'El cliente de esta cotización está inactivo.'
				WHEN q.valida_hasta < CAST(GETDATE() AS DATE)
				THEN 'Esta cotización ya venció. Haga una cotización nueva.'
				WHEN q.servicio_id IS NULL OR NOT EXISTS (SELECT 1 FROM detalles_cotizacion d
														  WHERE d.cotizacion_id = q.cotizacion_id
															AND d.actividad_id IS NOT NULL)
				THEN 'Esta cotización es antigua y no tiene actividades. Haga una cotización nueva.'
				ELSE '' END AS motivo,
		   ISNULL(q.servicio_id, 0) AS servicio_id,
		   ISNULL((SELECT MAX(d.cantidad_personas) FROM detalles_cotizacion d
				   WHERE d.cotizacion_id = q.cotizacion_id), 0) AS cantidad_personas
	FROM cotizaciones q
	LEFT JOIN clientes c ON c.identificacion_cliente = q.identificacion_cliente
	WHERE NOT EXISTS (SELECT 1 FROM ordenes o WHERE o.cotizacion_id = q.cotizacion_id)
	  -- Las vencidas ya no se muestran: no sirven para crear una orden.
	  AND q.valida_hasta >= CAST(GETDATE() AS DATE)
	  AND (@usuario_id IS NULL OR q.usuario_id = @usuario_id)
	  AND (@identificacion_cliente = '' OR q.identificacion_cliente = @identificacion_cliente)
	  AND (@texto = ''
		   OR q.cotizacion_id LIKE '%' + @texto + '%'
		   OR q.identificacion_cliente LIKE '%' + @texto + '%'
		   OR q.nombre_empresa LIKE '%' + @texto + '%'
		   OR ISNULL(q.nombre_cliente, '') + ' ' + ISNULL(q.apellido_cliente, '') LIKE '%' + @texto + '%')
	-- Primero las disponibles; dentro de cada grupo, las que vencen antes.
	ORDER BY CASE WHEN c.identificacion_cliente IS NOT NULL AND c.estado_cliente = 1
					   AND q.servicio_id IS NOT NULL
					   AND EXISTS (SELECT 1 FROM detalles_cotizacion d
								   WHERE d.cotizacion_id = q.cotizacion_id AND d.actividad_id IS NOT NULL)
				  THEN 0 ELSE 1 END,
			 q.valida_hasta, q.cotizacion_id;
END
GO

CREATE OR ALTER PROCEDURE sp_DetalleCotizacion
	@cotizacion_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT d.linea, d.concepto, d.cantidad, d.precio_unitario,
		   CAST(d.cantidad * d.precio_unitario AS MONEY) AS subtotal,
		   ISNULL(d.actividad_id, 0) AS actividad_id,
		   ISNULL(d.medida, 0) AS medida,
		   ISNULL(a.unidad, '') AS unidad,
		   ISNULL(d.cantidad_personas, 0) AS cantidad_personas
	FROM detalles_cotizacion d
	LEFT JOIN actividades a ON a.actividad_id = d.actividad_id
	WHERE d.cotizacion_id = @cotizacion_id
	ORDER BY d.linea;
END
GO

-- Encabezado de una cotizacion para imprimirla.
CREATE OR ALTER PROCEDURE sp_ObtenerCotizacion
	@cotizacion_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT q.cotizacion_id,
		   q.fecha_cotizacion,
		   q.valida_hasta,
		   ISNULL(q.identificacion_cliente, '') AS identificacion_cliente,
		   ISNULL(q.nombre_empresa, '') AS nombre_empresa,
		   LTRIM(RTRIM(ISNULL(q.nombre_cliente, '') + ' ' + ISNULL(q.apellido_cliente, ''))) AS contacto,
		   ISNULL(q.telefono_cliente, '') AS telefono_cliente,
		   ISNULL(q.correo_cliente, '') AS correo_cliente,
		   ISNULL(l.nombre_locacion, '') AS locacion,
		   ISNULL(q.direccion, '') AS direccion,
		   ISNULL(s.nombre_servicio, '') AS servicio,
		   ISNULL(q.observacion, '') AS observacion,
		   ISNULL(q.precio_cotizado, 0) AS precio_cotizado,
		   ISNULL((SELECT MAX(d.cantidad_personas) FROM detalles_cotizacion d
				   WHERE d.cotizacion_id = q.cotizacion_id), 0) AS cantidad_personas
	FROM cotizaciones q
	LEFT JOIN locaciones l ON l.locacion_id = q.locacion_id
	LEFT JOIN servicios s ON s.servicio_id = q.servicio_id
	WHERE q.cotizacion_id = @cotizacion_id;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarOrden
	@identificacion_cliente VARCHAR(30),
	@locacion_id INT,
	@supervisor_id INT,
	@vehiculo_id INT,
	@fecha_solicitud DATE,
	@fecha_servicio DATE,
	@estado_orden_id INT,
	@observacion VARCHAR(200),
	@turno VARCHAR(20),
	@piso_area VARCHAR(20),
	@empleados dbo.tipo_lista_empleados READONLY,
	@cotizacion_id VARCHAR(50),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT,
	@orden_id VARCHAR(50) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @orden_id = '';

	SET @identificacion_cliente = LTRIM(RTRIM(ISNULL(@identificacion_cliente, '')));
	SET @cotizacion_id = LTRIM(RTRIM(ISNULL(@cotizacion_id, '')));

	-- Toda orden nueva nace en Pendiente; despues avanza paso a paso en la gestion de ordenes.
	SET @estado_orden_id = (SELECT estado_orden_id FROM estados_orden WHERE nombre_estado_orden = 'Pendiente');

	DECLARE @servicio_id INT, @cantidad_personas INT, @nombre VARCHAR(100);

	IF @cotizacion_id = ''
	BEGIN
		SET @mensaje = 'Seleccione una cotización.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM cotizaciones WHERE cotizacion_id = @cotizacion_id)
	BEGIN
		SET @mensaje = 'La cotización no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM ordenes WHERE cotizacion_id = @cotizacion_id)
	BEGIN
		SET @mensaje = 'Esa cotización ya tiene una orden.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM cotizaciones
			   WHERE cotizacion_id = @cotizacion_id AND valida_hasta < CAST(GETDATE() AS DATE))
	BEGIN
		SET @mensaje = 'La cotización ya venció.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM cotizaciones
				   WHERE cotizacion_id = @cotizacion_id AND identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'El cliente no coincide con el de la cotización.';
		RETURN;
	END

	SELECT @servicio_id = servicio_id FROM cotizaciones WHERE cotizacion_id = @cotizacion_id;

	IF @servicio_id IS NULL
	   OR NOT EXISTS (SELECT 1 FROM detalles_cotizacion WHERE cotizacion_id = @cotizacion_id AND actividad_id IS NOT NULL)
	BEGIN
		SET @mensaje = 'La cotización no tiene actividades. Haga una nueva.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM clientes
				   WHERE identificacion_cliente = @identificacion_cliente AND estado_cliente = 1)
	BEGIN
		SET @mensaje = 'El cliente no existe o está inactivo.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM locaciones
				   WHERE locacion_id = @locacion_id AND identificacion_cliente = @identificacion_cliente)
	BEGIN
		SET @mensaje = 'La locación no pertenece al cliente.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM empleados WHERE empleado_id = @supervisor_id AND estado_empleado = 1)
	BEGIN
		SET @mensaje = 'El supervisor no existe o está inactivo.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM empleados e
				   INNER JOIN cargos ca ON ca.cargo_id = e.cargo_id
				   INNER JOIN roles r ON r.rol_id = ca.rol_id
				   WHERE e.empleado_id = @supervisor_id
					 AND r.nombre_rol IN ('Usuario Medio', 'Usuario Avanzado'))
	BEGIN
		SET @mensaje = 'El empleado elegido no tiene cargo de supervisor.';
		RETURN;
	END

	IF dbo.fn_EmpleadoEnProceso(@supervisor_id, '') = 1
	BEGIN
		SET @mensaje = 'El supervisor está en una orden en proceso.';
		RETURN;
	END

	-- Solo personal operativo: los supervisores y administradores no se asignan como empleados de la orden.
	IF EXISTS (SELECT 1 FROM @empleados x
			   INNER JOIN empleados e ON e.empleado_id = x.empleado_id
			   INNER JOIN cargos ca ON ca.cargo_id = e.cargo_id
			   INNER JOIN roles r ON r.rol_id = ca.rol_id
			   WHERE r.nombre_rol IN ('Usuario Medio', 'Usuario Avanzado'))
	BEGIN
		SET @mensaje = 'Solo se puede asignar personal operativo a la orden.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM vehiculos WHERE vehiculo_id = @vehiculo_id AND estado_vehiculo = 1)
	BEGIN
		SET @mensaje = 'El vehículo no existe o está inactivo.';
		RETURN;
	END

	SELECT @cantidad_personas = ISNULL(MAX(cantidad_personas), 0) FROM detalles_cotizacion WHERE cotizacion_id = @cotizacion_id;

	IF (SELECT COUNT(1) FROM @empleados) < @cantidad_personas
	BEGIN
		SET @mensaje = 'La cotización necesita al menos ' + CAST(@cantidad_personas AS VARCHAR(10)) + ' empleados.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @empleados x
			   WHERE NOT EXISTS (SELECT 1 FROM empleados e WHERE e.empleado_id = x.empleado_id AND e.estado_empleado = 1))
	BEGIN
		SET @mensaje = 'Uno de los empleados no existe o está inactivo.';
		RETURN;
	END

	-- La orden nace Pendiente: un empleado ocupado en otra orden "En proceso" se puede dejar aqui.
	-- La regla de una sola orden en proceso por empleado se revisa al pasar la orden a "En proceso".

	SET @nombre = NULL;

	SELECT TOP 1 @nombre = n.nombre
	FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id) n
	INNER JOIN productos p ON p.producto_id = n.producto_id
	WHERE n.tipo = 'P' AND n.cantidad > ISNULL(p.stock, 0);

	IF @nombre IS NOT NULL
	BEGIN
		SET @mensaje = LEFT('No hay stock suficiente de ' + @nombre + '.', 100);
		RETURN;
	END

	SELECT TOP 1 @nombre = n.nombre
	FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id) n
	WHERE n.tipo = 'E'
	  AND NOT EXISTS (SELECT 1 FROM equipos e
					  INNER JOIN estados_equipo ee ON ee.estado_equipo_id = e.estado_equipo_id
					  WHERE e.nombre_equipo = n.nombre AND ee.nombre_estado_equipo = 'Disponible'
						AND NOT EXISTS (SELECT 1 FROM orden_equipos oe
										WHERE oe.equipo_id = e.equipo_id AND ISNULL(oe.devuelto, 0) = 0));

	IF @nombre IS NOT NULL
	BEGIN
		SET @mensaje = LEFT('No hay equipo disponible: ' + @nombre + '.', 100);
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		DECLARE @siguiente INT;

		SELECT @siguiente = ISNULL(MAX(TRY_CAST(SUBSTRING(orden_id, 5, 20) AS INT)), 0) + 1
		FROM ordenes WITH (UPDLOCK, HOLDLOCK)
		WHERE orden_id LIKE 'ORD-%';

		SET @orden_id = 'ORD-' + RIGHT('000000' + CAST(@siguiente AS VARCHAR(10)), 6);

		INSERT INTO ordenes (orden_id, locacion_id, servicio_id, supervisor_id, vehiculo_id,
							 fecha_solicitud, fecha_servicio, estado_orden_id, observacion,
							 conformidad_cliente, identificacion_cliente, cotizacion_id)
		VALUES (@orden_id, @locacion_id, @servicio_id, @supervisor_id, @vehiculo_id,
				@fecha_solicitud, @fecha_servicio, @estado_orden_id, @observacion,
				NULL, @identificacion_cliente, @cotizacion_id);

		INSERT INTO orden_actividades (orden_id, actividad_id, estado, duracion_min)
		SELECT DISTINCT @orden_id, actividad_id, 0, NULL
		FROM detalles_cotizacion
		WHERE cotizacion_id = @cotizacion_id AND actividad_id IS NOT NULL;

		INSERT INTO orden_empleados (orden_id, empleado_id, turno, piso_area)
		SELECT @orden_id, empleado_id, @turno, @piso_area FROM @empleados;

		INSERT INTO orden_productos (orden_id, producto_id, cantidad)
		SELECT @orden_id, producto_id, cantidad
		FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id)
		WHERE tipo = 'P';

		UPDATE p
		SET p.stock = ISNULL(p.stock, 0) - n.cantidad
		FROM productos p
		INNER JOIN dbo.fn_NecesidadesCotizacion(@cotizacion_id) n ON n.producto_id = p.producto_id
		WHERE n.tipo = 'P';

		INSERT INTO orden_equipos (orden_id, equipo_id, fecha_asignacion, devuelto)
		SELECT @orden_id,
			   (SELECT MIN(e.equipo_id) FROM equipos e
				INNER JOIN estados_equipo ee ON ee.estado_equipo_id = e.estado_equipo_id
				WHERE e.nombre_equipo = n.nombre AND ee.nombre_estado_equipo = 'Disponible'
				  AND NOT EXISTS (SELECT 1 FROM orden_equipos oe
								  WHERE oe.equipo_id = e.equipo_id AND ISNULL(oe.devuelto, 0) = 0)),
			   @fecha_servicio, 0
		FROM dbo.fn_NecesidadesCotizacion(@cotizacion_id) n
		WHERE n.tipo = 'E';

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Orden registrada correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @orden_id = '';
		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Gestión de órdenes

-- @supervisor_id NULL = todas (administrador); con valor = solo las de ese supervisor.
CREATE OR ALTER PROCEDURE sp_ListarOrdenesGestion
	@supervisor_id INT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   o.identificacion_cliente,
		   ISNULL(c.nombre_empresa, '') AS nombre_empresa,
		   LTRIM(RTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, ''))) AS contacto,
		   ISNULL(s.nombre_servicio, '') AS servicio,
		   ISNULL(o.supervisor_id, 0) AS supervisor_id,
		   LTRIM(RTRIM(ISNULL(sup.nombre_empleado, '') + ' ' + ISNULL(sup.apellido_empleado, ''))) AS supervisor,
		   o.fecha_solicitud,
		   o.fecha_servicio,
		   ISNULL(o.estado_orden_id, 0) AS estado_orden_id,
		   ISNULL(eo.nombre_estado_orden, '') AS estado
	FROM ordenes o
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	LEFT JOIN empleados sup ON sup.empleado_id = o.supervisor_id
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE @supervisor_id IS NULL OR o.supervisor_id = @supervisor_id
	ORDER BY o.fecha_servicio DESC, o.orden_id DESC;
END
GO

CREATE OR ALTER PROCEDURE sp_DetalleOrdenGestion
	@orden_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   ISNULL(o.supervisor_id, 0) AS supervisor_id,
		   o.identificacion_cliente,
		   ISNULL(c.nombre_empresa, '') AS nombre_empresa,
		   LTRIM(RTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, ''))) AS contacto,
		   ISNULL(l.nombre_locacion, '') AS locacion,
		   ISNULL(l.tipo_locacion, '') AS tipo_locacion,
		   ISNULL(l.direccion, '') AS direccion,
		   ISNULL(oe.piso_area, '') AS piso_area,
		   ISNULL(oe.turno, '') AS turno,
		   CASE WHEN v.vehiculo_id IS NULL THEN ''
				ELSE LTRIM(RTRIM(ISNULL(v.placa, '') + ' (' + ISNULL(v.marca_vehiculo, '') + ' '
								 + ISNULL(v.modelo_vehiculo, '') + ')')) END AS vehiculo,
		   ISNULL(o.observacion, '') AS observacion,
		   ISNULL(eo.nombre_estado_orden, '') AS estado,
		   o.conformidad_cliente,
		   o.control_calidad_fecha,
		   ISNULL(uc.usuario, '') AS control_calidad_usuario,
		   ISNULL(o.control_calidad_nota, '') AS control_calidad_nota,
		   f.factura_id,
		   f.estado_pago,
		   f.precio_facturado,
		   f.fecha_factura
	FROM ordenes o
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN locaciones l ON l.locacion_id = o.locacion_id
	LEFT JOIN vehiculos v ON v.vehiculo_id = o.vehiculo_id
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	LEFT JOIN usuarios uc ON uc.usuario_id = o.control_calidad_usuario_id
	LEFT JOIN facturas f ON f.orden_id = o.orden_id AND f.estado_pago <> 'Anulada'
	OUTER APPLY (SELECT TOP 1 x.turno, x.piso_area
				 FROM orden_empleados x
				 WHERE x.orden_id = o.orden_id
				 ORDER BY x.empleado_id) oe
	WHERE o.orden_id = @orden_id;
END
GO

-- seccion: 1 actividades, 2 empleados, 3 productos, 4 equipos
CREATE OR ALTER PROCEDURE sp_ListasOrdenGestion
	@orden_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT seccion, texto
	FROM
	(
		SELECT 1 AS seccion,
			   CAST(CASE WHEN ISNULL(oa.estado, 0) = 1 THEN NCHAR(10003) + N' ' ELSE NCHAR(8226) + N' ' END
					+ ISNULL(a.descripcion, '')
					+ CASE WHEN oa.duracion_min IS NOT NULL
						   THEN N' (' + CAST(oa.duracion_min AS NVARCHAR(10)) + N' min)' ELSE N'' END
					AS NVARCHAR(200)) AS texto
		FROM orden_actividades oa
		INNER JOIN actividades a ON a.actividad_id = oa.actividad_id
		WHERE oa.orden_id = @orden_id

		UNION ALL

		SELECT 2,
			   CAST(LTRIM(RTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')))
					+ CASE WHEN ca.nombre_cargo IS NOT NULL THEN N' (' + ca.nombre_cargo + N')' ELSE N'' END
					AS NVARCHAR(200))
		FROM orden_empleados oe
		INNER JOIN empleados e ON e.empleado_id = oe.empleado_id
		LEFT JOIN cargos ca ON ca.cargo_id = e.cargo_id
		WHERE oe.orden_id = @orden_id

		UNION ALL

		SELECT 3,
			   CAST(N'Producto: ' + ISNULL(p.nombre_producto, '') + N' ' + NCHAR(215) + N' '
					+ CAST(ISNULL(op.cantidad, 0) AS NVARCHAR(10)) AS NVARCHAR(200))
		FROM orden_productos op
		INNER JOIN productos p ON p.producto_id = op.producto_id
		WHERE op.orden_id = @orden_id

		UNION ALL

		SELECT 4,
			   CAST(N'Equipo: ' + LTRIM(RTRIM(ISNULL(q.nombre_equipo, '') + ' ' + ISNULL(q.marca_equipo, '')
											   + ' ' + ISNULL(q.modelo_equipo, '')))
					+ CASE WHEN ISNULL(oq.devuelto, 0) = 1 THEN N' (devuelto)' ELSE N' (en uso)' END
					AS NVARCHAR(200))
		FROM orden_equipos oq
		INNER JOIN equipos q ON q.equipo_id = oq.equipo_id
		WHERE oq.orden_id = @orden_id
	) listas
	ORDER BY seccion, texto;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarActividadesPorOrden
	@orden_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT a.actividad_id,
		   a.descripcion,
		   a.frecuencia,
		   a.precio,
		   ISNULL(oa.estado, 0) AS estado,
		   oa.duracion_min,
		   oa.fecha_marcado,
		   ISNULL(u.usuario, '') AS marcado_por
	FROM orden_actividades oa
	INNER JOIN actividades a ON a.actividad_id = oa.actividad_id
	LEFT JOIN usuarios u ON u.usuario_id = oa.usuario_id
	WHERE oa.orden_id = @orden_id
	ORDER BY a.descripcion;
END
GO

CREATE OR ALTER PROCEDURE sp_CambiarEstadoOrden
	@orden_id VARCHAR(50),
	@estado_orden_id INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @actual VARCHAR(25), @nuevo VARCHAR(25);

	DECLARE @actual_id INT = (SELECT estado_orden_id FROM ordenes WHERE orden_id = @orden_id);

	SELECT @actual = eo.nombre_estado_orden
	FROM ordenes o
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE o.orden_id = @orden_id;

	IF NOT EXISTS (SELECT 1 FROM ordenes WHERE orden_id = @orden_id)
	BEGIN
		SET @mensaje = 'La orden no existe.';
		RETURN;
	END

	SELECT @nuevo = nombre_estado_orden FROM estados_orden WHERE estado_orden_id = @estado_orden_id;

	IF @nuevo IS NULL
	BEGIN
		SET @mensaje = 'El estado no existe.';
		RETURN;
	END

	IF ISNULL(@actual, '') IN ('Completada', 'Cancelada')
	BEGIN
		SET @mensaje = 'La orden ya está ' + LOWER(@actual) + ' y no se puede cambiar.';
		RETURN;
	END

	-- Una orden que ya empezo no vuelve a pendiente (sus productos ya se usaron)
	IF @nuevo = 'Pendiente' AND ISNULL(@actual, '') = 'En proceso'
	BEGIN
		SET @mensaje = 'Una orden en proceso no puede volver a pendiente.';
		RETURN;
	END

	-- La orden avanza paso a paso: Pendiente -> En proceso -> Completada
	IF @nuevo = 'Completada' AND ISNULL(@actual, '') <> 'En proceso'
	BEGIN
		SET @mensaje = 'Primero pase la orden a En proceso.';
		RETURN;
	END

	IF @nuevo = 'Completada'
	BEGIN
		DECLARE @pendientes INT = (SELECT COUNT(1) FROM orden_actividades
								   WHERE orden_id = @orden_id AND ISNULL(estado, 0) = 0);

		IF @pendientes > 0
		BEGIN
			SET @mensaje = 'Faltan ' + CAST(@pendientes AS VARCHAR(10)) + ' actividades por revisar en el control de calidad.';
			RETURN;
		END

		IF NOT EXISTS (SELECT 1 FROM ordenes WHERE orden_id = @orden_id AND control_calidad_fecha IS NOT NULL)
		BEGIN
			SET @mensaje = 'La orden se completa con el control de calidad.';
			RETURN;
		END
	END

	IF @nuevo = 'En proceso' AND ISNULL(@actual, '') <> 'En proceso'
	BEGIN
		DECLARE @ocupado VARCHAR(100);

		SELECT TOP 1 @ocupado = LTRIM(RTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')))
		FROM empleados e
		WHERE (e.empleado_id = (SELECT supervisor_id FROM ordenes WHERE orden_id = @orden_id)
			   OR e.empleado_id IN (SELECT empleado_id FROM orden_empleados WHERE orden_id = @orden_id))
		  AND dbo.fn_EmpleadoEnProceso(e.empleado_id, @orden_id) = 1;

		IF @ocupado IS NOT NULL
		BEGIN
			SET @mensaje = LEFT(@ocupado + ' ya está en otra orden en proceso.', 100);
			RETURN;
		END
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Solo cambia si nadie la cambio mientras tanto (evita devolver el stock dos veces)
		UPDATE ordenes SET estado_orden_id = @estado_orden_id
		WHERE orden_id = @orden_id AND ISNULL(estado_orden_id, 0) = ISNULL(@actual_id, 0);

		IF @@ROWCOUNT = 0
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La orden cambió de estado mientras tanto. Actualice la lista.';
			RETURN;
		END

		-- Al cancelar una orden que aun no empezo se devuelve el stock de los productos.
		-- Si ya estaba en proceso, los productos ya se usaron y no se devuelven.
		IF @nuevo = 'Cancelada' AND ISNULL(@actual, '') <> 'En proceso'
		BEGIN
			UPDATE p
			SET p.stock = ISNULL(p.stock, 0) + op.cantidad
			FROM productos p
			INNER JOIN orden_productos op ON op.producto_id = p.producto_id
			WHERE op.orden_id = @orden_id;
		END

		-- Al cerrar la orden (completada o cancelada) los equipos quedan libres
		IF @nuevo IN ('Completada', 'Cancelada')
		BEGIN
			UPDATE orden_equipos SET devuelto = 1 WHERE orden_id = @orden_id;
		END

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'La orden ahora está ' + LOWER(@nuevo) + '.';

		IF @nuevo = 'Cancelada' AND ISNULL(@actual, '') = 'En proceso'
			SET @mensaje = 'Orden cancelada. Los productos ya se usaron y no vuelven al inventario.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Control de calidad de una orden
-- Una orden en proceso solo se completa si todas sus actividades fueron revisadas (marcadas como hechas).
-- Si falta alguna, la orden sigue en proceso. Al aprobarla queda guardado quién la revisó y cuándo.
CREATE OR ALTER PROCEDURE sp_CompletarOrdenConControl
	@orden_id VARCHAR(50),
	@nota VARCHAR(500) = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @estado VARCHAR(25), @total INT, @pendientes INT, @completada INT, @r INT, @m VARCHAR(100);

	SELECT @estado = eo.nombre_estado_orden
	FROM ordenes o
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE o.orden_id = @orden_id;

	IF NOT EXISTS (SELECT 1 FROM ordenes WHERE orden_id = @orden_id)
	BEGIN
		SET @mensaje = 'La orden no existe.';
		RETURN;
	END

	IF ISNULL(@estado, '') <> 'En proceso'
	BEGIN
		SET @mensaje = 'El control de calidad se hace a una orden en proceso.';
		RETURN;
	END

	IF LEN(ISNULL(@nota, '')) > 200
	BEGIN
		SET @mensaje = 'La nota del control no puede tener más de 200 caracteres.';
		RETURN;
	END

	SELECT @total = COUNT(1),
		   @pendientes = SUM(CASE WHEN ISNULL(estado, 0) = 0 THEN 1 ELSE 0 END)
	FROM orden_actividades
	WHERE orden_id = @orden_id;

	IF ISNULL(@total, 0) = 0
	BEGIN
		SET @mensaje = 'La orden no tiene actividades para revisar.';
		RETURN;
	END

	IF @pendientes > 0
	BEGIN
		SET @mensaje = 'Faltan ' + CAST(@pendientes AS VARCHAR(10)) + ' de ' + CAST(@total AS VARCHAR(10))
					 + ' actividades por revisar. La orden sigue en proceso.';
		RETURN;
	END

	UPDATE ordenes
	SET control_calidad_fecha = GETDATE(),
		control_calidad_usuario_id = TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
		control_calidad_nota = NULLIF(LTRIM(RTRIM(ISNULL(@nota, ''))), '')
	WHERE orden_id = @orden_id;

	SET @completada = (SELECT estado_orden_id FROM estados_orden WHERE nombre_estado_orden = 'Completada');

	EXEC sp_CambiarEstadoOrden @orden_id, @completada, @r OUTPUT, @m OUTPUT;

	IF @r = 0
	BEGIN
		-- No se pudo completar: el control no queda aprobado
		UPDATE ordenes
		SET control_calidad_fecha = NULL, control_calidad_usuario_id = NULL, control_calidad_nota = NULL
		WHERE orden_id = @orden_id;

		SET @mensaje = @m;
		RETURN;
	END

	SET @resultado = 1;
	SET @mensaje = 'Control de calidad aprobado. La orden quedó completada.';
END
GO

CREATE OR ALTER PROCEDURE sp_MarcarActividadOrden
	@orden_id VARCHAR(50),
	@actividad_id INT,
	@estado BIT,
	@duracion_min INT = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM orden_actividades WHERE orden_id = @orden_id AND actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad no pertenece a la orden.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM ordenes o
				   INNER JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
				   WHERE o.orden_id = @orden_id AND eo.nombre_estado_orden = 'En proceso')
	BEGIN
		SET @mensaje = 'Solo se marcan actividades de una orden en proceso.';
		RETURN;
	END

	IF @duracion_min IS NOT NULL AND @duracion_min < 0
	BEGIN
		SET @mensaje = 'La duración no puede ser negativa.';
		RETURN;
	END

	UPDATE orden_actividades
	SET estado = @estado,
		duracion_min = CASE WHEN @estado = 1 THEN @duracion_min ELSE NULL END,
		usuario_id = CASE WHEN @estado = 1 THEN TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT) ELSE NULL END,
		fecha_marcado = CASE WHEN @estado = 1 THEN GETDATE() ELSE NULL END
	WHERE orden_id = @orden_id AND actividad_id = @actividad_id;

	SET @resultado = 1;
	SET @mensaje = 'La actividad se actualizó correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_RegistrarConformidadOrden
	@orden_id VARCHAR(50),
	@conformidad BIT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @estado VARCHAR(25);

	SELECT @estado = eo.nombre_estado_orden
	FROM ordenes o
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE o.orden_id = @orden_id;

	IF NOT EXISTS (SELECT 1 FROM ordenes WHERE orden_id = @orden_id)
	BEGIN
		SET @mensaje = 'La orden no existe.';
		RETURN;
	END

	IF ISNULL(@estado, '') <> 'Completada'
	BEGIN
		SET @mensaje = 'La conformidad solo se registra en órdenes completadas.';
		RETURN;
	END

	UPDATE ordenes SET conformidad_cliente = @conformidad WHERE orden_id = @orden_id;

	SET @resultado = 1;
	SET @mensaje = 'La conformidad del cliente se registró correctamente.';
END
GO

-- Inventario

CREATE OR ALTER PROCEDURE sp_BuscarInventario
	@texto VARCHAR(50) = NULL,
	@tipo VARCHAR(10) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));
	SET @tipo = UPPER(LTRIM(RTRIM(ISNULL(@tipo, ''))));

	WITH unidades AS
	(
		SELECT ISNULL(e.nombre_equipo, '') AS nombre_equipo,
			   ISNULL(e.tipo_equipo, '') AS tipo_equipo,
			   ISNULL(e.marca_equipo, '') AS marca_equipo,
			   ISNULL(e.modelo_equipo, '') AS modelo_equipo,
			   CASE WHEN EXISTS (SELECT 1 FROM orden_equipos oe
								 WHERE oe.equipo_id = e.equipo_id AND ISNULL(oe.devuelto, 0) = 0)
					THEN 0 ELSE 1 END AS libre,
			   (SELECT TOP 1 ce.precio_unitario FROM compras_equipos ce
				WHERE ce.equipo_id = e.equipo_id) AS costo
		FROM equipos e
	),
	grupos AS
	(
		SELECT nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo,
			   COUNT(1) AS total,
			   SUM(libre) AS disponible,
			   SUM(costo) AS valor
		FROM unidades
		GROUP BY nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo
	)
	SELECT tipo, nombre, categoria, marca_modelo, disponible, total, proveedor, valor
	FROM
	(
		SELECT 'Producto' AS tipo,
			   p.nombre_producto AS nombre,
			   p.tipo_producto AS categoria,
			   N'—' AS marca_modelo,
			   N'—' AS disponible,
			   ISNULL(p.stock, 0) AS total,
			   (SELECT TOP 1 pr.nombre_proveedor
				FROM compras_productos cp
				INNER JOIN compras c ON c.compra_id = cp.compra_id
				INNER JOIN proveedores pr ON pr.proveedor_id = c.proveedor_id
				WHERE cp.producto_id = p.producto_id
				ORDER BY c.fecha_compra DESC, c.compra_id DESC) AS proveedor,
			   CAST(ISNULL(p.stock, 0) *
					(SELECT SUM(cp.cantidad * cp.precio_unitario) / NULLIF(SUM(cp.cantidad), 0)
					 FROM compras_productos cp
					 WHERE cp.producto_id = p.producto_id) AS MONEY) AS valor
		FROM productos p
		WHERE @tipo IN ('', 'PRODUCTO')
		  AND (@texto = '' OR p.nombre_producto LIKE '%' + @texto + '%' OR p.tipo_producto LIKE '%' + @texto + '%')

		UNION ALL

		SELECT 'Equipo' AS tipo,
			   g.nombre_equipo AS nombre,
			   g.tipo_equipo AS categoria,
			   LTRIM(RTRIM(g.marca_equipo + ' ' + g.modelo_equipo)) AS marca_modelo,
			   CAST(g.disponible AS NVARCHAR(10)) AS disponible,
			   g.total,
			   (SELECT TOP 1 pr.nombre_proveedor
				FROM equipos e
				INNER JOIN compras_equipos ce ON ce.equipo_id = e.equipo_id
				INNER JOIN compras c ON c.compra_id = ce.compra_id
				INNER JOIN proveedores pr ON pr.proveedor_id = c.proveedor_id
				WHERE ISNULL(e.nombre_equipo, '') = g.nombre_equipo
				  AND ISNULL(e.tipo_equipo, '') = g.tipo_equipo
				  AND ISNULL(e.marca_equipo, '') = g.marca_equipo
				  AND ISNULL(e.modelo_equipo, '') = g.modelo_equipo
				ORDER BY c.fecha_compra DESC, c.compra_id DESC) AS proveedor,
			   CAST(g.valor AS MONEY) AS valor
		FROM grupos g
		WHERE @tipo IN ('', 'EQUIPO')
		  AND (@texto = '' OR g.nombre_equipo LIKE '%' + @texto + '%' OR g.tipo_equipo LIKE '%' + @texto + '%'
			   OR g.marca_equipo LIKE '%' + @texto + '%' OR g.modelo_equipo LIKE '%' + @texto + '%')
	) inventario
	ORDER BY tipo DESC, nombre;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarProductosInventario
	@texto VARCHAR(50) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));

	SELECT producto_id, nombre_producto, tipo_producto, ISNULL(stock, 0) AS stock
	FROM productos
	WHERE @texto = '' OR nombre_producto LIKE '%' + @texto + '%' OR tipo_producto LIKE '%' + @texto + '%'
	ORDER BY nombre_producto;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarEquiposInventario
	@texto VARCHAR(50) = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SET @texto = LTRIM(RTRIM(ISNULL(@texto, '')));

	SELECT ISNULL(nombre_equipo, '') AS nombre_equipo,
		   ISNULL(tipo_equipo, '') AS tipo_equipo,
		   ISNULL(marca_equipo, '') AS marca_equipo,
		   ISNULL(modelo_equipo, '') AS modelo_equipo,
		   COUNT(1) AS total
	FROM equipos
	WHERE @texto = '' OR nombre_equipo LIKE '%' + @texto + '%' OR tipo_equipo LIKE '%' + @texto + '%'
	   OR marca_equipo LIKE '%' + @texto + '%' OR modelo_equipo LIKE '%' + @texto + '%'
	GROUP BY ISNULL(nombre_equipo, ''), ISNULL(tipo_equipo, ''), ISNULL(marca_equipo, ''), ISNULL(modelo_equipo, '')
	ORDER BY nombre_equipo, marca_equipo, modelo_equipo;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarProveedores
AS
BEGIN
	SET NOCOUNT ON;

	SELECT proveedor_id, nombre_proveedor, telefono_proveedor, correo_proveedor
	FROM proveedores
	ORDER BY nombre_proveedor;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarProveedor
	@nombre_proveedor VARCHAR(50),
	@telefono_proveedor VARCHAR(50),
	@correo_proveedor VARCHAR(50),
	@proveedor_id INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @proveedor_id = NULL;
	SET @resultado = 0;
	SET @mensaje = '';

	SET @nombre_proveedor = LTRIM(RTRIM(ISNULL(@nombre_proveedor, '')));

	IF @nombre_proveedor = ''
	BEGIN
		SET @mensaje = 'El nombre del proveedor es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM proveedores WHERE nombre_proveedor = @nombre_proveedor)
	BEGIN
		SET @mensaje = 'Ya existe un proveedor con ese nombre.';
		RETURN;
	END

	INSERT INTO proveedores (nombre_proveedor, telefono_proveedor, correo_proveedor)
	VALUES (@nombre_proveedor, @telefono_proveedor, @correo_proveedor);

	SET @proveedor_id = CAST(SCOPE_IDENTITY() AS INT);
	SET @resultado = 1;
	SET @mensaje = 'Proveedor registrado correctamente.';
END
GO

-- Servicios y actividades
-- Las actividades son independientes: una actividad puede estar suelta o en varios servicios, y un servicio reúne varias actividades.
-- Cada actividad necesita rangos de personas, al menos un producto y al menos un equipo.

CREATE OR ALTER PROCEDURE sp_ListarServiciosGestion
AS
BEGIN
	SET NOCOUNT ON;

	SELECT s.servicio_id,
		   ISNULL(s.nombre_servicio, '') AS nombre_servicio,
		   (SELECT COUNT(*) FROM servicio_actividades sa WHERE sa.servicio_id = s.servicio_id) AS cantidad_actividades
	FROM servicios s
	ORDER BY s.nombre_servicio;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarServiciosConActividades
AS
BEGIN
	SET NOCOUNT ON;

	SELECT s.servicio_id, s.nombre_servicio
	FROM servicios s
	WHERE EXISTS (SELECT 1 FROM servicio_actividades sa WHERE sa.servicio_id = s.servicio_id)
	ORDER BY s.nombre_servicio;
END
GO

CREATE OR ALTER PROCEDURE sp_GuardarServicio
	@servicio_id INT,
	@nombre_servicio VARCHAR(30),
	@id_guardado INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @id_guardado = @servicio_id;
	SET @resultado = 0;
	SET @mensaje = '';

	SET @nombre_servicio = LTRIM(RTRIM(ISNULL(@nombre_servicio, '')));

	IF @nombre_servicio = ''
	BEGIN
		SET @mensaje = 'El nombre del servicio es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM servicios WHERE nombre_servicio = @nombre_servicio AND servicio_id <> ISNULL(@servicio_id, 0))
	BEGIN
		SET @mensaje = 'Ya existe un servicio con ese nombre.';
		RETURN;
	END

	IF ISNULL(@servicio_id, 0) = 0
	BEGIN
		INSERT INTO servicios (nombre_servicio) VALUES (@nombre_servicio);
		SET @id_guardado = CAST(SCOPE_IDENTITY() AS INT);
		SET @mensaje = 'Servicio registrado. Ahora agréguele sus actividades.';
	END
	ELSE
	BEGIN
		IF NOT EXISTS (SELECT 1 FROM servicios WHERE servicio_id = @servicio_id)
		BEGIN
			SET @mensaje = 'El servicio no existe.';
			RETURN;
		END

		UPDATE servicios SET nombre_servicio = @nombre_servicio WHERE servicio_id = @servicio_id;
		SET @mensaje = 'Servicio actualizado correctamente.';
	END

	SET @resultado = 1;
END
GO

CREATE OR ALTER PROCEDURE sp_EliminarServicio
	@servicio_id INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM servicios WHERE servicio_id = @servicio_id)
	BEGIN
		SET @mensaje = 'El servicio no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM cotizaciones WHERE servicio_id = @servicio_id)
	   OR EXISTS (SELECT 1 FROM ordenes WHERE servicio_id = @servicio_id)
	BEGIN
		SET @mensaje = 'El servicio ya se usó en cotizaciones u órdenes y no se puede eliminar.';
		RETURN;
	END

	-- Las actividades del servicio no se borran: quedan sueltas o en otros servicios
	DELETE FROM servicio_actividades WHERE servicio_id = @servicio_id;
	DELETE FROM servicios WHERE servicio_id = @servicio_id;

	SET @resultado = 1;
	SET @mensaje = 'Servicio eliminado correctamente.';
END
GO

CREATE OR ALTER PROCEDURE sp_ListarActividadesGestion
	@servicio_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT a.actividad_id,
		   ISNULL(a.descripcion, '') AS descripcion,
		   ISNULL(a.unidad, '') AS unidad,
		   ISNULL(a.rendimiento, 0) AS rendimiento,
		   ISNULL((SELECT STRING_AGG(s.nombre_servicio, ', ') WITHIN GROUP (ORDER BY s.nombre_servicio)
				   FROM servicio_actividades sa
				   INNER JOIN servicios s ON s.servicio_id = sa.servicio_id
				   WHERE sa.actividad_id = a.actividad_id), '') AS servicios,
		   (SELECT COUNT(*) FROM actividad_rangos r WHERE r.actividad_id = a.actividad_id) AS cantidad_rangos,
		   (SELECT COUNT(*) FROM actividad_productos p WHERE p.actividad_id = a.actividad_id) AS cantidad_productos,
		   (SELECT COUNT(*) FROM actividad_equipos e WHERE e.actividad_id = a.actividad_id) AS cantidad_equipos
	FROM actividades a
	WHERE ISNULL(@servicio_id, 0) = 0
	   OR EXISTS (SELECT 1 FROM servicio_actividades sa WHERE sa.servicio_id = @servicio_id AND sa.actividad_id = a.actividad_id)
	ORDER BY a.descripcion;
END
GO

-- Actividades que todavía no están en el servicio (para reutilizarlas)
CREATE OR ALTER PROCEDURE sp_ListarActividadesDisponibles
	@servicio_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT a.actividad_id,
		   ISNULL(a.descripcion, '') AS descripcion,
		   ISNULL(a.unidad, '') AS unidad
	FROM actividades a
	WHERE NOT EXISTS (SELECT 1 FROM servicio_actividades sa
					  WHERE sa.servicio_id = @servicio_id AND sa.actividad_id = a.actividad_id)
	ORDER BY a.descripcion;
END
GO

CREATE OR ALTER PROCEDURE sp_AgregarActividadServicio
	@servicio_id INT,
	@actividad_id INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM servicios WHERE servicio_id = @servicio_id)
	BEGIN
		SET @mensaje = 'El servicio no existe.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM actividades WHERE actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM servicio_actividades WHERE servicio_id = @servicio_id AND actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad ya está en el servicio.';
		RETURN;
	END

	INSERT INTO servicio_actividades (servicio_id, actividad_id) VALUES (@servicio_id, @actividad_id);

	SET @resultado = 1;
	SET @mensaje = 'Actividad agregada al servicio.';
END
GO

CREATE OR ALTER PROCEDURE sp_QuitarActividadServicio
	@servicio_id INT,
	@actividad_id INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM servicio_actividades WHERE servicio_id = @servicio_id AND actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad no está en el servicio.';
		RETURN;
	END

	DELETE FROM servicio_actividades WHERE servicio_id = @servicio_id AND actividad_id = @actividad_id;

	SET @resultado = 1;
	SET @mensaje = 'Actividad quitada del servicio. La actividad no se borró.';
END
GO

CREATE OR ALTER PROCEDURE sp_ListarUnidadesMedida
AS
BEGIN
	SET NOCOUNT ON;

	SELECT nombre_unidad FROM unidades_medida ORDER BY nombre_unidad;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarRangosActividad
	@actividad_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT desde, hasta, cantidad_personas
	FROM actividad_rangos
	WHERE actividad_id = @actividad_id
	ORDER BY desde;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarProductosActividad
	@actividad_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT p.producto_id,
		   ISNULL(p.nombre_producto, '') AS nombre_producto,
		   ISNULL(p.tipo_producto, '') AS tipo_producto,
		   ap.cantidad_por_unidad
	FROM actividad_productos ap
	INNER JOIN productos p ON p.producto_id = ap.producto_id
	WHERE ap.actividad_id = @actividad_id
	ORDER BY p.nombre_producto;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarEquiposActividad
	@actividad_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT nombre_equipo
	FROM actividad_equipos
	WHERE actividad_id = @actividad_id
	ORDER BY nombre_equipo;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarProductosCatalogo
AS
BEGIN
	SET NOCOUNT ON;

	SELECT producto_id,
		   ISNULL(nombre_producto, '') AS nombre_producto,
		   ISNULL(tipo_producto, '') AS tipo_producto
	FROM productos
	ORDER BY nombre_producto;
END
GO

CREATE OR ALTER PROCEDURE sp_ListarEquiposCatalogo
AS
BEGIN
	SET NOCOUNT ON;

	SELECT nombre_equipo
	FROM
	(
		SELECT nombre_equipo FROM equipos WHERE nombre_equipo IS NOT NULL
		UNION
		SELECT nombre_equipo FROM actividad_equipos
	) t
	ORDER BY nombre_equipo;
END
GO

CREATE OR ALTER PROCEDURE sp_GuardarActividad
	@actividad_id INT,
	@servicio_id INT,
	@descripcion VARCHAR(50),
	@unidad VARCHAR(20),
	@rendimiento DECIMAL(10, 2),
	@rangos dbo.tipo_actividad_rangos READONLY,
	@productos dbo.tipo_actividad_productos READONLY,
	@productos_nuevos dbo.tipo_actividad_productos_nuevos READONLY,
	@equipos dbo.tipo_actividad_equipos READONLY,
	@id_guardado INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @id_guardado = ISNULL(@actividad_id, 0);
	SET @resultado = 0;
	SET @mensaje = '';

	SET @descripcion = LTRIM(RTRIM(ISNULL(@descripcion, '')));
	SET @unidad = LTRIM(RTRIM(ISNULL(@unidad, '')));

	IF ISNULL(@servicio_id, 0) <> 0 AND NOT EXISTS (SELECT 1 FROM servicios WHERE servicio_id = @servicio_id)
	BEGIN
		SET @mensaje = 'El servicio no existe.';
		RETURN;
	END

	IF @descripcion = ''
	BEGIN
		SET @mensaje = 'El nombre de la actividad es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM actividades WHERE descripcion = @descripcion AND actividad_id <> ISNULL(@actividad_id, 0))
	BEGIN
		SET @mensaje = 'Ya existe una actividad con ese nombre. Búsquela y agréguela al servicio.';
		RETURN;
	END

	IF @unidad = ''
	BEGIN
		SET @mensaje = 'La unidad de medida es obligatoria.';
		RETURN;
	END

	IF ISNULL(@rendimiento, 0) <= 0
	BEGIN
		SET @mensaje = 'El rendimiento debe ser mayor que cero.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @rangos)
	BEGIN
		SET @mensaje = 'Agregue al menos un rango de personas.';
		RETURN;
	END

	IF (SELECT MIN(desde) FROM @rangos) > 0.01
	BEGIN
		SET @mensaje = 'El primer rango de personas debe empezar en 0.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @rangos WHERE desde < 0 OR cantidad_personas < 1 OR (hasta IS NOT NULL AND hasta <= desde))
	BEGIN
		SET @mensaje = 'Hay un rango de personas con valores no válidos.';
		RETURN;
	END

	IF EXISTS (SELECT desde FROM @rangos GROUP BY desde HAVING COUNT(*) > 1)
	BEGIN
		SET @mensaje = 'Hay rangos de personas repetidos.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @productos) AND NOT EXISTS (SELECT 1 FROM @productos_nuevos)
	BEGIN
		SET @mensaje = 'La actividad necesita al menos un producto.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos WHERE cantidad_por_unidad <= 0)
	   OR EXISTS (SELECT 1 FROM @productos_nuevos WHERE cantidad_por_unidad <= 0)
	BEGIN
		SET @mensaje = 'La cantidad de cada producto debe ser mayor que cero.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos t WHERE NOT EXISTS (SELECT 1 FROM productos p WHERE p.producto_id = t.producto_id))
	BEGIN
		SET @mensaje = 'Hay un producto que no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos_nuevos WHERE LTRIM(RTRIM(nombre_producto)) = '')
	BEGIN
		SET @mensaje = 'El nombre de un producto nuevo está vacío.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos_nuevos n
			   WHERE EXISTS (SELECT 1 FROM productos p
							 WHERE p.nombre_producto = LTRIM(RTRIM(n.nombre_producto))
							   AND ISNULL(p.tipo_producto, '') = LTRIM(RTRIM(n.tipo_producto))))
	   OR EXISTS (SELECT LTRIM(RTRIM(nombre_producto)), LTRIM(RTRIM(tipo_producto)) FROM @productos_nuevos
				  GROUP BY LTRIM(RTRIM(nombre_producto)), LTRIM(RTRIM(tipo_producto)) HAVING COUNT(*) > 1)
	BEGIN
		SET @mensaje = 'Un producto nuevo ya está registrado.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @equipos)
	BEGIN
		SET @mensaje = 'La actividad necesita al menos un equipo.';
		RETURN;
	END

	IF ISNULL(@actividad_id, 0) <> 0 AND NOT EXISTS (SELECT 1 FROM actividades WHERE actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad no existe.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		IF ISNULL(@actividad_id, 0) = 0
		BEGIN
			INSERT INTO actividades (descripcion, frecuencia, precio, unidad, rendimiento)
			VALUES (@descripcion, NULL, NULL, @unidad, @rendimiento);

			SET @id_guardado = CAST(SCOPE_IDENTITY() AS INT);
			SET @mensaje = 'Actividad registrada correctamente.';

			-- Si se creó desde un servicio, queda agregada a ese servicio
			IF ISNULL(@servicio_id, 0) <> 0
				INSERT INTO servicio_actividades (servicio_id, actividad_id) VALUES (@servicio_id, @id_guardado);
		END
		ELSE
		BEGIN
			UPDATE actividades
			SET descripcion = @descripcion, unidad = @unidad, rendimiento = @rendimiento
			WHERE actividad_id = @actividad_id;

			DELETE FROM actividad_rangos WHERE actividad_id = @actividad_id;
			DELETE FROM actividad_productos WHERE actividad_id = @actividad_id;
			DELETE FROM actividad_equipos WHERE actividad_id = @actividad_id;

			SET @mensaje = 'Actividad actualizada correctamente.';
		END

		INSERT INTO actividad_rangos (actividad_id, desde, hasta, cantidad_personas)
		SELECT @id_guardado, desde, hasta, cantidad_personas FROM @rangos;

		INSERT INTO actividad_productos (actividad_id, producto_id, cantidad_por_unidad)
		SELECT @id_guardado, producto_id, cantidad_por_unidad FROM @productos;

		INSERT INTO productos (nombre_producto, tipo_producto, stock)
		SELECT LTRIM(RTRIM(nombre_producto)), LTRIM(RTRIM(tipo_producto)), 0 FROM @productos_nuevos;

		INSERT INTO actividad_productos (actividad_id, producto_id, cantidad_por_unidad)
		SELECT @id_guardado, p.producto_id, n.cantidad_por_unidad
		FROM @productos_nuevos n
		INNER JOIN productos p ON p.nombre_producto = LTRIM(RTRIM(n.nombre_producto))
							  AND ISNULL(p.tipo_producto, '') = LTRIM(RTRIM(n.tipo_producto));

		INSERT INTO actividad_equipos (actividad_id, nombre_equipo)
		SELECT @id_guardado, nombre_equipo FROM @equipos;

		-- Una unidad nueva queda disponible para las demás actividades
		IF NOT EXISTS (SELECT 1 FROM unidades_medida WHERE nombre_unidad = @unidad)
			INSERT INTO unidades_medida (nombre_unidad) VALUES (@unidad);

		COMMIT TRANSACTION;
		SET @resultado = 1;
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @id_guardado = ISNULL(@actividad_id, 0);
		SET @mensaje = LEFT('No se pudo guardar la actividad: ' + ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_EliminarActividad
	@actividad_id INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	IF NOT EXISTS (SELECT 1 FROM actividades WHERE actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM detalles_cotizacion WHERE actividad_id = @actividad_id)
	   OR EXISTS (SELECT 1 FROM orden_actividades WHERE actividad_id = @actividad_id)
	BEGIN
		SET @mensaje = 'La actividad ya se usó en cotizaciones u órdenes y no se puede eliminar.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		DELETE FROM servicio_actividades WHERE actividad_id = @actividad_id;
		DELETE FROM actividad_rangos WHERE actividad_id = @actividad_id;
		DELETE FROM actividad_productos WHERE actividad_id = @actividad_id;
		DELETE FROM actividad_equipos WHERE actividad_id = @actividad_id;
		DELETE FROM actividades WHERE actividad_id = @actividad_id;

		COMMIT TRANSACTION;
		SET @resultado = 1;
		SET @mensaje = 'Actividad eliminada correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT('No se pudo eliminar la actividad: ' + ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Un producto nuevo nace ligado a las actividades donde se usa (como minimo una).
CREATE OR ALTER PROCEDURE sp_InsertarProductoConActividades
	@nombre_producto VARCHAR(50),
	@tipo_producto VARCHAR(20),
	@actividades dbo.tipo_producto_actividades READONLY,
	@producto_id INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @producto_id = NULL;
	SET @resultado = 0;
	SET @mensaje = '';

	SET @nombre_producto = LTRIM(RTRIM(ISNULL(@nombre_producto, '')));
	SET @tipo_producto = LTRIM(RTRIM(ISNULL(@tipo_producto, '')));

	IF @nombre_producto = ''
	BEGIN
		SET @mensaje = 'El nombre del producto es obligatorio.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @actividades)
	BEGIN
		SET @mensaje = 'Elija al menos una actividad donde se usa el producto.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @actividades WHERE cantidad_por_unidad <= 0)
	BEGIN
		SET @mensaje = 'La cantidad por unidad debe ser mayor que cero.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @actividades t WHERE NOT EXISTS (SELECT 1 FROM actividades a WHERE a.actividad_id = t.actividad_id))
	BEGIN
		SET @mensaje = 'Hay una actividad que no existe.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM productos WHERE nombre_producto = @nombre_producto AND ISNULL(tipo_producto, '') = @tipo_producto)
	BEGIN
		SET @mensaje = 'Ese producto ya está registrado.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		INSERT INTO productos (nombre_producto, tipo_producto, stock)
		VALUES (@nombre_producto, @tipo_producto, 0);

		SET @producto_id = CAST(SCOPE_IDENTITY() AS INT);

		INSERT INTO actividad_productos (actividad_id, producto_id, cantidad_por_unidad)
		SELECT actividad_id, @producto_id, cantidad_por_unidad FROM @actividades;

		COMMIT TRANSACTION;
		SET @resultado = 1;
		SET @mensaje = 'Producto registrado y ligado a sus actividades.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @producto_id = NULL;
		SET @mensaje = LEFT('No se pudo registrar el producto: ' + ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Un equipo nuevo se liga por nombre a las actividades que lo usan (como minimo una).
CREATE OR ALTER PROCEDURE sp_VincularEquipoActividades
	@nombre_equipo VARCHAR(50),
	@actividades dbo.tipo_equipo_actividades READONLY,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	SET @nombre_equipo = LTRIM(RTRIM(ISNULL(@nombre_equipo, '')));

	IF @nombre_equipo = ''
	BEGIN
		SET @mensaje = 'El nombre del equipo es obligatorio.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @actividades)
	BEGIN
		SET @mensaje = 'Elija al menos una actividad donde se usa el equipo.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @actividades t WHERE NOT EXISTS (SELECT 1 FROM actividades a WHERE a.actividad_id = t.actividad_id))
	BEGIN
		SET @mensaje = 'Hay una actividad que no existe.';
		RETURN;
	END

	INSERT INTO actividad_equipos (actividad_id, nombre_equipo)
	SELECT t.actividad_id, @nombre_equipo
	FROM @actividades t
	WHERE NOT EXISTS (SELECT 1 FROM actividad_equipos x WHERE x.actividad_id = t.actividad_id AND x.nombre_equipo = @nombre_equipo);

	SET @resultado = 1;
	SET @mensaje = 'Equipo ligado a sus actividades.';
END
GO

CREATE OR ALTER PROCEDURE sp_RegistrarIngresoInventario
	@proveedor_id INT,
	@firma_empleado_id INT,
	@numero_factura VARCHAR(50),
	@fecha_compra DATE,
	@productos dbo.tipo_ingreso_productos READONLY,
	@equipos dbo.tipo_ingreso_equipos READONLY,
	@compra_id INT OUTPUT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @compra_id = NULL;
	SET @resultado = 0;
	SET @mensaje = '';

	SET @numero_factura = LTRIM(RTRIM(ISNULL(@numero_factura, '')));

	IF NOT EXISTS (SELECT 1 FROM proveedores WHERE proveedor_id = @proveedor_id)
	BEGIN
		SET @mensaje = 'El proveedor no existe.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM empleados WHERE empleado_id = @firma_empleado_id)
	BEGIN
		SET @mensaje = 'El empleado que recibe no existe.';
		RETURN;
	END

	IF @numero_factura = ''
	BEGIN
		SET @mensaje = 'El número de factura es obligatorio.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM compras WHERE numero_factura = @numero_factura)
	BEGIN
		SET @mensaje = 'Ya existe una compra con ese número de factura.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @productos) AND NOT EXISTS (SELECT 1 FROM @equipos)
	BEGIN
		SET @mensaje = 'La lista a ingresar está vacía.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos WHERE ISNULL(cantidad, 0) <= 0 OR ISNULL(precio_unitario, -1) < 0)
	   OR EXISTS (SELECT 1 FROM @equipos WHERE ISNULL(cantidad, 0) <= 0 OR ISNULL(precio_unitario, -1) < 0)
	BEGIN
		SET @mensaje = 'Hay cantidades o precios no válidos en la lista.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @productos x WHERE NOT EXISTS (SELECT 1 FROM productos p WHERE p.producto_id = x.producto_id))
	BEGIN
		SET @mensaje = 'Uno de los productos de la lista no existe.';
		RETURN;
	END

	DECLARE @estado_disponible INT = (SELECT TOP 1 estado_equipo_id FROM estados_equipo
									 WHERE nombre_estado_equipo = 'Disponible');

	DECLARE @lista TABLE
	(
		fila INT IDENTITY(1,1),
		nombre_equipo VARCHAR(50),
		tipo_equipo VARCHAR(50),
		marca_equipo VARCHAR(50),
		modelo_equipo VARCHAR(50),
		cantidad INT,
		precio_unitario MONEY
	);

	INSERT INTO @lista (nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo, cantidad, precio_unitario)
	SELECT nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo, cantidad, precio_unitario
	FROM @equipos;

	BEGIN TRY
		BEGIN TRANSACTION;

		INSERT INTO compras (proveedor_id, firma_empleado_id, numero_factura, fecha_compra)
		VALUES (@proveedor_id, @firma_empleado_id, @numero_factura, @fecha_compra);

		SET @compra_id = CAST(SCOPE_IDENTITY() AS INT);

		INSERT INTO compras_productos (compra_id, producto_id, cantidad, precio_unitario)
		SELECT @compra_id, producto_id, cantidad, precio_unitario
		FROM @productos;

		UPDATE p
		SET p.stock = ISNULL(p.stock, 0) + x.cantidad
		FROM productos p
		INNER JOIN (SELECT producto_id, SUM(cantidad) AS cantidad
					FROM @productos
					GROUP BY producto_id) x ON x.producto_id = p.producto_id;

		DECLARE @fila INT = 1;
		DECLARE @total_filas INT = (SELECT COUNT(1) FROM @lista);
		DECLARE @unidad INT;
		DECLARE @cantidad INT;
		DECLARE @precio MONEY;
		DECLARE @equipo_id INT;

		WHILE @fila <= @total_filas
		BEGIN
			SELECT @cantidad = cantidad, @precio = precio_unitario FROM @lista WHERE fila = @fila;
			SET @unidad = 1;

			WHILE @unidad <= @cantidad
			BEGIN
				INSERT INTO equipos (nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo, estado_equipo_id)
				SELECT nombre_equipo, tipo_equipo, marca_equipo, modelo_equipo, @estado_disponible
				FROM @lista WHERE fila = @fila;

				SET @equipo_id = CAST(SCOPE_IDENTITY() AS INT);

				INSERT INTO compras_equipos (compra_id, equipo_id, precio_unitario)
				VALUES (@compra_id, @equipo_id, @precio);

				SET @unidad = @unidad + 1;
			END

			SET @fila = @fila + 1;
		END

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Ingreso registrado correctamente (factura ' + @numero_factura + ').';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @compra_id = NULL;
		SET @resultado = 0;
		SET @mensaje = LEFT('No se pudo registrar el ingreso: ' + ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_ListarEmpleadosInventario
AS
BEGIN
	SET NOCOUNT ON;

	SELECT empleado_id,
		   LTRIM(RTRIM(ISNULL(nombre_empleado, '') + ' ' + ISNULL(apellido_empleado, ''))) AS nombre_completo
	FROM empleados
	WHERE estado_empleado = 1
	ORDER BY nombre_empleado, apellido_empleado;
END
GO

-- Facturación y cotizaciones

CREATE OR ALTER PROCEDURE sp_ListarFormasPago
AS
BEGIN
	SET NOCOUNT ON;

	SELECT forma_pago_id, nombre_forma_pago
	FROM formas_pago
	ORDER BY forma_pago_id;
END
GO

-- Las líneas de la orden salen de su cotización (una por actividad). Sin cotización, de las actividades.
CREATE OR ALTER PROCEDURE sp_DetalleOrdenFactura
	@orden_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	IF EXISTS (SELECT 1 FROM ordenes o
			   INNER JOIN detalles_cotizacion d ON d.cotizacion_id = o.cotizacion_id
			   WHERE o.orden_id = @orden_id)
	BEGIN
		SELECT d.concepto,
			   d.cantidad,
			   CAST(d.precio_unitario AS DECIMAL(12, 2)) AS precio_unitario
		FROM ordenes o
		INNER JOIN detalles_cotizacion d ON d.cotizacion_id = o.cotizacion_id
		WHERE o.orden_id = @orden_id
		ORDER BY d.linea;
	END
	ELSE
	BEGIN
		SELECT ISNULL(a.descripcion, '') +
			   CASE WHEN ISNULL(a.frecuencia, '') = '' THEN '' ELSE ' (' + a.frecuencia + ')' END AS concepto,
			   1 AS cantidad,
			   CAST(ISNULL(a.precio, 0) AS DECIMAL(12, 2)) AS precio_unitario
		FROM orden_actividades oa
		INNER JOIN actividades a ON a.actividad_id = oa.actividad_id
		WHERE oa.orden_id = @orden_id
		ORDER BY a.descripcion;
	END
END
GO

CREATE OR ALTER PROCEDURE sp_InsertarCotizacion
	@identificacion_cliente VARCHAR(30),
	@nombre_empresa VARCHAR(50),
	@nombre_cliente VARCHAR(50),
	@apellido_cliente VARCHAR(50),
	@telefono_cliente VARCHAR(50),
	@correo_cliente VARCHAR(50),
	@locacion_id INT = NULL,
	@direccion VARCHAR(80),
	@fecha_cotizacion DATE,
	@valida_hasta DATE,
	@observacion VARCHAR(200),
	@servicio_id INT,
	@lineas dbo.tipo_lista_medidas READONLY,
	@porcentaje_descuento DECIMAL(5, 2) = 0,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT,
	@cotizacion_id VARCHAR(50) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @cotizacion_id = '';

	SET @nombre_cliente = LTRIM(RTRIM(ISNULL(@nombre_cliente, '')));
	SET @identificacion_cliente = REPLACE(REPLACE(LTRIM(RTRIM(ISNULL(@identificacion_cliente, ''))), '-', ''), ' ', '');

	IF @nombre_cliente = ''
	BEGIN
		SET @mensaje = 'El nombre del contacto es obligatorio.';
		RETURN;
	END

	IF @locacion_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM locaciones WHERE locacion_id = @locacion_id)
	BEGIN
		SET @mensaje = 'La locación no existe.';
		RETURN;
	END

	IF @valida_hasta < @fecha_cotizacion
	BEGIN
		SET @mensaje = 'La fecha de validez no puede ser anterior a la cotización.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM servicios WHERE servicio_id = @servicio_id)
	BEGIN
		SET @mensaje = 'El servicio no existe.';
		RETURN;
	END

	SET @porcentaje_descuento = ISNULL(@porcentaje_descuento, 0);

	IF @porcentaje_descuento < 0 OR @porcentaje_descuento >= 100
	BEGIN
		SET @mensaje = 'El descuento debe ser mayor o igual a 0 y menor que 100.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM @lineas)
	BEGIN
		SET @mensaje = 'La cotización necesita al menos una actividad.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @lineas WHERE medida <= 0)
	BEGIN
		SET @mensaje = 'Todas las actividades necesitan una medida mayor que 0.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM @lineas x WHERE NOT EXISTS (SELECT 1 FROM actividades a WHERE a.actividad_id = x.actividad_id))
	BEGIN
		SET @mensaje = 'Una de las actividades no existe.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		DECLARE @siguiente INT;
		DECLARE @tasa DECIMAL(6, 4) = ISNULL((SELECT valor FROM parametros_costeo WHERE clave = 'ISV'), 0.15);
		DECLARE @subtotal DECIMAL(12, 2) = (SELECT ISNULL(SUM(precio), 0) FROM dbo.fn_CotizarLineas(@lineas));
		DECLARE @descuento DECIMAL(12, 2) = ROUND(@subtotal * @porcentaje_descuento / 100, 2);
		DECLARE @base DECIMAL(12, 2) = @subtotal - @descuento;
		DECLARE @total DECIMAL(12, 2) = @base + ROUND(@base * @tasa, 2);

		SELECT @siguiente = ISNULL(MAX(TRY_CAST(SUBSTRING(cotizacion_id, 5, 20) AS INT)), 0) + 1
		FROM cotizaciones WITH (UPDLOCK, HOLDLOCK)
		WHERE cotizacion_id LIKE 'COT-%';

		SET @cotizacion_id = 'COT-' + RIGHT('000000' + CAST(@siguiente AS VARCHAR(10)), 6);

		INSERT INTO cotizaciones (cotizacion_id, identificacion_cliente, nombre_empresa, nombre_cliente,
								  apellido_cliente, telefono_cliente, correo_cliente, locacion_id, direccion,
								  fecha_cotizacion, valida_hasta, observacion, precio_cotizado, servicio_id, usuario_id)
		VALUES (@cotizacion_id, NULLIF(LTRIM(RTRIM(@identificacion_cliente)), ''), NULLIF(@nombre_empresa, ''),
				@nombre_cliente, NULLIF(@apellido_cliente, ''), NULLIF(@telefono_cliente, ''),
				NULLIF(@correo_cliente, ''), @locacion_id, @direccion,
				@fecha_cotizacion, @valida_hasta, NULLIF(@observacion, ''), @total, @servicio_id,
				TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT));

		INSERT INTO detalles_cotizacion (cotizacion_id, linea, concepto, cantidad, precio_unitario,
										actividad_id, medida, cantidad_personas)
		SELECT @cotizacion_id, ROW_NUMBER() OVER (ORDER BY actividad_id), concepto, 1, precio,
			   actividad_id, medida, cantidad_personas
		FROM dbo.fn_CotizarLineas(@lineas);

		-- El descuento se guarda como una linea negativa: asi la orden y la factura lo heredan solos.
		IF @descuento > 0
			INSERT INTO detalles_cotizacion (cotizacion_id, linea, concepto, cantidad, precio_unitario)
			SELECT @cotizacion_id, MAX(linea) + 1,
				   'Descuento (' + CAST(CAST(@porcentaje_descuento AS FLOAT) AS VARCHAR(10)) + '%)',
				   1, -@descuento
			FROM detalles_cotizacion
			WHERE cotizacion_id = @cotizacion_id;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Cotización registrada correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @cotizacion_id = '';
		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Contado (1 cuota): factura pagada. De 6 a 24 cuotas: crédito con cuenta por cobrar y cuotas mensuales.
CREATE OR ALTER PROCEDURE sp_InsertarFactura
	@orden_id VARCHAR(50),
	@fecha_factura DATE,
	@forma_pago_id INT,
	@numero_cuotas INT,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT,
	@factura_id INT OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @factura_id = NULL;

	IF NOT EXISTS (SELECT 1 FROM ordenes o
				   INNER JOIN estados_orden e ON e.estado_orden_id = o.estado_orden_id
				   WHERE o.orden_id = @orden_id AND e.nombre_estado_orden = 'Completada')
	BEGIN
		SET @mensaje = 'La orden no existe o no está completada.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM facturas WHERE orden_id = @orden_id AND estado_pago <> 'Anulada')
	BEGIN
		SET @mensaje = 'Esta orden ya fue facturada.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM formas_pago WHERE forma_pago_id = @forma_pago_id)
	BEGIN
		SET @mensaje = 'El método de pago no existe.';
		RETURN;
	END

	IF @numero_cuotas < 1 OR @numero_cuotas > 24
	BEGIN
		SET @mensaje = 'El número de cuotas debe estar entre 1 y 24.';
		RETURN;
	END

	CREATE TABLE #lineas (concepto VARCHAR(150), cantidad INT, precio_unitario DECIMAL(12, 2));
	INSERT INTO #lineas EXEC sp_DetalleOrdenFactura @orden_id;

	IF NOT EXISTS (SELECT 1 FROM #lineas)
	BEGIN
		SET @mensaje = 'La orden no tiene servicios para facturar.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		DECLARE @tasa DECIMAL(6, 4) = ISNULL((SELECT valor FROM parametros_costeo WHERE clave = 'ISV'), 0.15);
		DECLARE @subtotal DECIMAL(12, 2) = (SELECT ISNULL(SUM(cantidad * precio_unitario), 0) FROM #lineas);
		DECLARE @total DECIMAL(12, 2) = @subtotal + ROUND(@subtotal * @tasa, 2);
		DECLARE @contado BIT = CASE WHEN @numero_cuotas = 1 THEN 1 ELSE 0 END;

		INSERT INTO facturas (orden_id, fecha_factura, tipo_pago, estado_pago, fecha_pago,
							  forma_pago_id, precio_facturado)
		VALUES (@orden_id, @fecha_factura,
				CASE WHEN @contado = 1 THEN 'Contado' ELSE 'Credito' END,
				CASE WHEN @contado = 1 THEN 'Pagada' ELSE 'Pendiente' END,
				CASE WHEN @contado = 1 THEN @fecha_factura ELSE NULL END,
				@forma_pago_id, @total);

		SET @factura_id = CAST(SCOPE_IDENTITY() AS INT);

		INSERT INTO detalles_factura (factura_id, linea, concepto, cantidad, precio_unitario, adicional)
		SELECT @factura_id, ROW_NUMBER() OVER (ORDER BY (SELECT 1)), concepto, cantidad, precio_unitario, 0
		FROM #lineas;

		IF @contado = 0
		BEGIN
			INSERT INTO cuentas_por_cobrar (factura_id, monto_total, prima, numero_cuotas,
											frecuencia, fecha_inicio, estado_cuenta)
			VALUES (@factura_id, @total, 0, @numero_cuotas, 'Mensual', @fecha_factura, 'Vigente');

			DECLARE @cuenta_id INT = CAST(SCOPE_IDENTITY() AS INT);
			DECLARE @cuota DECIMAL(12, 2) = ROUND(@total / @numero_cuotas, 2);

			-- La última cuota absorbe la diferencia por redondeo
			;WITH n AS
			(
				SELECT 1 AS num
				UNION ALL
				SELECT num + 1 FROM n WHERE num < @numero_cuotas
			)
			INSERT INTO cuotas (cuenta_id, numero_cuota, fecha_vencimiento, monto_cuota, monto_pagado, estado_cuota)
			SELECT @cuenta_id, num, DATEADD(MONTH, num, @fecha_factura),
				   CASE WHEN num = @numero_cuotas THEN @total - @cuota * (@numero_cuotas - 1) ELSE @cuota END,
				   0, 'Pendiente'
			FROM n;
		END

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Factura registrada correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @factura_id = NULL;
		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerFactura
	@factura_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT f.factura_id,
		   f.orden_id,
		   f.fecha_factura,
		   f.tipo_pago,
		   f.estado_pago,
		   f.fecha_pago,
		   ISNULL(fp.nombre_forma_pago, '') AS nombre_forma_pago,
		   ISNULL(f.precio_facturado, 0) AS precio_facturado,
		   ISNULL(o.identificacion_cliente, '') AS identificacion_cliente,
		   ISNULL(c.nombre_empresa, '') AS nombre_empresa,
		   ISNULL(c.nombre_cliente, '') AS nombre_cliente,
		   ISNULL(c.apellido_cliente, '') AS apellido_cliente,
		   ISNULL(c.telefono_cliente, '') AS telefono_cliente,
		   ISNULL(c.correo_cliente, '') AS correo_cliente,
		   ISNULL(l.nombre_locacion, '') AS nombre_locacion,
		   ISNULL(l.tipo_locacion, '') AS tipo_locacion,
		   ISNULL(l.direccion, '') AS direccion,
		   ISNULL(f.motivo_anulacion, '') AS motivo_anulacion,
		   pg.pagado,
		   ISNULL(f.precio_facturado, 0) - pg.pagado AS saldo
	FROM facturas f
	INNER JOIN ordenes o ON o.orden_id = f.orden_id
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN locaciones l ON l.locacion_id = o.locacion_id
	LEFT JOIN formas_pago fp ON fp.forma_pago_id = f.forma_pago_id
	CROSS APPLY (SELECT CASE WHEN f.tipo_pago = 'Credito'
							 THEN ISNULL((SELECT SUM(ISNULL(q.monto_pagado, 0))
										  FROM cuentas_por_cobrar cc
										  INNER JOIN cuotas q ON q.cuenta_id = cc.cuenta_id
										  WHERE cc.factura_id = f.factura_id), 0)
							 WHEN f.estado_pago = 'Pagada' THEN ISNULL(f.precio_facturado, 0)
							 ELSE 0 END AS pagado) pg
	WHERE f.factura_id = @factura_id;
END
GO

CREATE OR ALTER PROCEDURE sp_DetalleFactura
	@factura_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT linea,
		   CASE WHEN adicional = 1 THEN 'Adicional' ELSE 'Servicio' END AS tipo,
		   concepto,
		   cantidad,
		   precio_unitario,
		   CAST(cantidad * precio_unitario AS DECIMAL(12, 2)) AS subtotal
	FROM detalles_factura
	WHERE factura_id = @factura_id
	ORDER BY linea;
END
GO

CREATE OR ALTER PROCEDURE sp_CuotasFactura
	@factura_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT q.cuota_id,
		   q.numero_cuota,
		   q.fecha_vencimiento,
		   q.monto_cuota,
		   ISNULL(q.monto_pagado, 0) AS monto_pagado,
		   q.monto_cuota - ISNULL(q.monto_pagado, 0) AS saldo,
		   q.estado_cuota
	FROM cuentas_por_cobrar cpc
	INNER JOIN cuotas q ON q.cuenta_id = cpc.cuenta_id
	WHERE cpc.factura_id = @factura_id
	ORDER BY q.numero_cuota;
END
GO

CREATE OR ALTER PROCEDURE sp_ObtenerOrdenFactura
	@orden_id VARCHAR(50)
AS
BEGIN
	SET NOCOUNT ON;

	SELECT o.orden_id,
		   o.fecha_servicio,
		   ISNULL(o.cotizacion_id, '') AS cotizacion_id,
		   ISNULL(o.identificacion_cliente, '') AS identificacion_cliente,
		   ISNULL(c.nombre_empresa, '') AS nombre_empresa,
		   ISNULL(c.nombre_cliente, '') AS nombre_cliente,
		   ISNULL(c.apellido_cliente, '') AS apellido_cliente,
		   ISNULL(c.telefono_cliente, '') AS telefono_cliente,
		   ISNULL(c.correo_cliente, '') AS correo_cliente,
		   ISNULL(l.nombre_locacion, '') AS nombre_locacion,
		   ISNULL(l.tipo_locacion, '') AS tipo_locacion,
		   ISNULL(l.direccion, '') AS direccion,
		   ISNULL(s.nombre_servicio, '') AS nombre_servicio,
		   CASE WHEN eo.nombre_estado_orden = 'Completada'
				 AND NOT EXISTS (SELECT 1 FROM facturas f WHERE f.orden_id = o.orden_id AND f.estado_pago <> 'Anulada')
				THEN 1 ELSE 0 END AS facturable
	FROM ordenes o
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN locaciones l ON l.locacion_id = o.locacion_id
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	WHERE o.orden_id = @orden_id;
END
GO

-- Cómo quedan las cuotas si se abona un monto: el abono cubre primero las cuotas más antiguas.
CREATE OR ALTER FUNCTION dbo.fn_AplicarAbono (@factura_id INT, @monto MONEY)
RETURNS TABLE
AS
RETURN
(
	WITH c AS
	(
		SELECT q.cuota_id, q.numero_cuota, q.fecha_vencimiento, q.monto_cuota,
			   ISNULL(q.monto_pagado, 0) AS pagado,
			   q.monto_cuota - ISNULL(q.monto_pagado, 0) AS pendiente
		FROM cuotas q
		INNER JOIN cuentas_por_cobrar cc ON cc.cuenta_id = q.cuenta_id
		WHERE cc.factura_id = @factura_id
	),
	a AS
	(
		SELECT c.*,
			   ISNULL(SUM(c.pendiente) OVER (ORDER BY c.numero_cuota
											 ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING), 0) AS antes
		FROM c
	),
	b AS
	(
		SELECT a.*,
			   CASE WHEN @monto - a.antes <= 0 THEN 0
					WHEN @monto - a.antes >= a.pendiente THEN a.pendiente
					ELSE @monto - a.antes END AS aplicado
		FROM a
	)
	SELECT b.cuota_id, b.numero_cuota, b.fecha_vencimiento, b.monto_cuota, b.pagado,
		   b.aplicado,
		   b.pagado + b.aplicado AS nuevo_pagado,
		   b.monto_cuota - b.pagado - b.aplicado AS nuevo_saldo,
		   CASE WHEN b.pagado + b.aplicado >= b.monto_cuota THEN 'Pagada'
				WHEN b.fecha_vencimiento < CAST(GETDATE() AS DATE) THEN 'Vencida'
				WHEN b.pagado + b.aplicado > 0 THEN 'Parcial'
				ELSE 'Pendiente' END AS nuevo_estado
	FROM b
);
GO

CREATE OR ALTER PROCEDURE sp_SimularAbono
	@factura_id INT,
	@monto MONEY
AS
BEGIN
	SET NOCOUNT ON;

	SELECT numero_cuota, fecha_vencimiento, monto_cuota, pagado, aplicado, nuevo_pagado, nuevo_saldo, nuevo_estado
	FROM dbo.fn_AplicarAbono(@factura_id, @monto)
	ORDER BY numero_cuota;
END
GO

-- Deja la cuenta y la factura en su estado correcto despues de un pago.
CREATE OR ALTER PROCEDURE sp_RecalcularEstadoFactura
	@factura_id INT,
	@fecha DATE
AS
BEGIN
	SET NOCOUNT ON;

	DECLARE @cuenta_id INT = (SELECT cuenta_id FROM cuentas_por_cobrar WHERE factura_id = @factura_id);

	IF NOT EXISTS (SELECT 1 FROM cuotas WHERE cuenta_id = @cuenta_id AND estado_cuota <> 'Pagada')
	BEGIN
		UPDATE cuentas_por_cobrar SET estado_cuenta = 'Pagada' WHERE cuenta_id = @cuenta_id;

		UPDATE facturas
		SET estado_pago = 'Pagada', fecha_pago = @fecha
		WHERE factura_id = @factura_id;
	END
	ELSE IF EXISTS (SELECT 1 FROM cuotas WHERE cuenta_id = @cuenta_id AND estado_cuota = 'Vencida')
		UPDATE cuentas_por_cobrar SET estado_cuenta = 'Vencida' WHERE cuenta_id = @cuenta_id;
	ELSE
		UPDATE cuentas_por_cobrar SET estado_cuenta = 'Vigente' WHERE cuenta_id = @cuenta_id;
END
GO

-- El abono usa el metodo de pago que se eligio al crear la factura.
CREATE OR ALTER PROCEDURE sp_RegistrarAbono
	@factura_id INT,
	@monto MONEY,
	@fecha_abono DATE = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @fecha_abono = ISNULL(@fecha_abono, CAST(GETDATE() AS DATE));

	IF ISNULL(@monto, 0) <= 0
	BEGIN
		SET @mensaje = 'El abono debe ser mayor que 0.';
		RETURN;
	END

	-- El dinero se maneja con 2 decimales (centavos)
	IF @monto <> ROUND(@monto, 2)
	BEGIN
		SET @mensaje = 'El abono solo puede tener 2 decimales.';
		RETURN;
	END

	DECLARE @tipo VARCHAR(10), @estado VARCHAR(50), @forma_pago_id INT, @saldo MONEY, @bloqueo INT;
	DECLARE @recurso NVARCHAR(100) = 'abono_factura_' + CAST(@factura_id AS VARCHAR(20));
	DECLARE @nuevas TABLE (cuota_id INT, aplicado MONEY, nuevo_pagado MONEY, nuevo_estado VARCHAR(20));

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Solo un abono a la vez por factura: el saldo se lee y se calcula ya con el candado puesto
		EXEC @bloqueo = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive',
									  @LockOwner = 'Transaction', @LockTimeout = 15000;

		IF @bloqueo < 0
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura está ocupada. Intente de nuevo.';
			RETURN;
		END

		SELECT @tipo = tipo_pago, @estado = estado_pago, @forma_pago_id = forma_pago_id
		FROM facturas WHERE factura_id = @factura_id;

		IF @tipo IS NULL
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura no existe.';
			RETURN;
		END

		IF @tipo <> 'Credito'
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'Solo las facturas a crédito reciben abonos.';
			RETURN;
		END

		IF @estado = 'Anulada'
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura está anulada.';
			RETURN;
		END

		IF @estado = 'Pagada'
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura ya está pagada.';
			RETURN;
		END

		SELECT @saldo = SUM(q.monto_cuota - ISNULL(q.monto_pagado, 0))
		FROM cuentas_por_cobrar cc
		INNER JOIN cuotas q ON q.cuenta_id = cc.cuenta_id
		WHERE cc.factura_id = @factura_id;

		IF @monto > @saldo
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'El abono supera el saldo pendiente: ' + CAST(@saldo AS VARCHAR(20)) + '.';
			RETURN;
		END

		INSERT INTO @nuevas
		SELECT cuota_id, aplicado, nuevo_pagado, nuevo_estado
		FROM dbo.fn_AplicarAbono(@factura_id, @monto);

		UPDATE q
		SET q.monto_pagado = n.nuevo_pagado,
			q.estado_cuota = n.nuevo_estado,
			q.fecha_pago = @fecha_abono,
			q.forma_pago_id = @forma_pago_id
		FROM cuotas q
		INNER JOIN @nuevas n ON n.cuota_id = q.cuota_id
		WHERE n.aplicado > 0;

		INSERT INTO abonos (factura_id, fecha_abono, monto, forma_pago_id, saldo_despues, concepto)
		VALUES (@factura_id, @fecha_abono, @monto, @forma_pago_id, @saldo - @monto, 'Abono');

		INSERT INTO abono_cuotas (abono_id, cuota_id, monto)
		SELECT SCOPE_IDENTITY(), cuota_id, aplicado
		FROM @nuevas
		WHERE aplicado > 0;

		EXEC sp_RecalcularEstadoFactura @factura_id, @fecha_abono;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'El abono se registró correctamente.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Deshacer un abono mal registrado
-- Solo se puede deshacer el ultimo abono vigente de la factura. El abono queda anulado con su motivo
-- y las cuotas vuelven a como estaban antes de ese abono.
CREATE OR ALTER PROCEDURE sp_AnularAbono
	@abono_id INT,
	@motivo VARCHAR(100),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @factura_id INT, @anulado BIT, @estado VARCHAR(50), @saldo MONEY;

	SELECT @factura_id = a.factura_id, @anulado = a.anulado, @estado = f.estado_pago
	FROM abonos a
	INNER JOIN facturas f ON f.factura_id = a.factura_id
	WHERE a.abono_id = @abono_id;

	IF @factura_id IS NULL
	BEGIN
		SET @mensaje = 'El abono no existe.';
		RETURN;
	END

	IF @anulado = 1
	BEGIN
		SET @mensaje = 'El abono ya fue deshecho.';
		RETURN;
	END

	IF @estado = 'Anulada'
	BEGIN
		SET @mensaje = 'La factura está anulada.';
		RETURN;
	END

	IF @motivo IS NULL OR LEN(LTRIM(RTRIM(@motivo))) < 5
	BEGIN
		SET @mensaje = 'El motivo debe tener al menos 5 caracteres.';
		RETURN;
	END

	IF EXISTS (SELECT 1 FROM abonos WHERE factura_id = @factura_id AND anulado = 0 AND abono_id > @abono_id)
	BEGIN
		SET @mensaje = 'Solo se puede deshacer el último abono de la factura.';
		RETURN;
	END

	IF NOT EXISTS (SELECT 1 FROM abono_cuotas WHERE abono_id = @abono_id)
	BEGIN
		SET @mensaje = 'Este abono es anterior y no se puede deshacer. Anule la factura si hace falta.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Se reclama el abono primero: si otro clic ya lo deshizo, no se resta dos veces
		UPDATE abonos
		SET anulado = 1,
			motivo_anulacion = LTRIM(RTRIM(@motivo)),
			fecha_anulacion = CAST(GETDATE() AS DATE)
		WHERE abono_id = @abono_id AND anulado = 0;

		IF @@ROWCOUNT = 0
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'El abono ya fue deshecho.';
			RETURN;
		END

		UPDATE q
		SET q.monto_pagado = ISNULL(q.monto_pagado, 0) - ac.monto,
			q.estado_cuota = CASE WHEN ISNULL(q.monto_pagado, 0) - ac.monto >= q.monto_cuota THEN 'Pagada'
								  WHEN ISNULL(q.monto_pagado, 0) - ac.monto > 0 THEN 'Parcial'
								  WHEN q.fecha_vencimiento < CAST(GETDATE() AS DATE) THEN 'Vencida'
								  ELSE 'Pendiente' END,
			q.fecha_pago = CASE WHEN ISNULL(q.monto_pagado, 0) - ac.monto > 0 THEN q.fecha_pago ELSE NULL END,
			q.forma_pago_id = CASE WHEN ISNULL(q.monto_pagado, 0) - ac.monto > 0 THEN q.forma_pago_id ELSE NULL END
		FROM cuotas q
		INNER JOIN abono_cuotas ac ON ac.cuota_id = q.cuota_id
		WHERE ac.abono_id = @abono_id;

		UPDATE facturas
		SET estado_pago = 'Pendiente', fecha_pago = NULL
		WHERE factura_id = @factura_id AND estado_pago = 'Pagada';

		EXEC sp_RecalcularEstadoFactura @factura_id, NULL;

		SELECT @saldo = SUM(q.monto_cuota - ISNULL(q.monto_pagado, 0))
		FROM cuentas_por_cobrar cc
		INNER JOIN cuotas q ON q.cuenta_id = cc.cuenta_id
		WHERE cc.factura_id = @factura_id;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Abono deshecho. El saldo pendiente es ' + CAST(@saldo AS VARCHAR(20)) + '.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

-- Salda de un solo clic lo que falta de una cuota, con el metodo de pago de la factura.
CREATE OR ALTER PROCEDURE sp_SaldarCuota
	@cuota_id INT,
	@fecha_pago DATE = NULL,
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';
	SET @fecha_pago = ISNULL(@fecha_pago, CAST(GETDATE() AS DATE));

	DECLARE @factura_id INT, @forma_pago_id INT, @numero INT, @saldo MONEY, @saldo_total MONEY,
			@estado_factura VARCHAR(50), @bloqueo INT, @recurso NVARCHAR(100);

	SELECT @factura_id = cc.factura_id
	FROM cuotas q
	INNER JOIN cuentas_por_cobrar cc ON cc.cuenta_id = q.cuenta_id
	WHERE q.cuota_id = @cuota_id;

	IF @factura_id IS NULL
	BEGIN
		SET @mensaje = 'La cuota no existe.';
		RETURN;
	END

	SET @recurso = 'abono_factura_' + CAST(@factura_id AS VARCHAR(20));

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Mismo candado que sp_RegistrarAbono: las cuotas de una factura se pagan de una en una
		EXEC @bloqueo = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive',
									  @LockOwner = 'Transaction', @LockTimeout = 15000;

		IF @bloqueo < 0
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura está ocupada. Intente de nuevo.';
			RETURN;
		END

		SELECT @estado_factura = f.estado_pago,
			   @forma_pago_id = f.forma_pago_id,
			   @numero = q.numero_cuota,
			   @saldo = q.monto_cuota - ISNULL(q.monto_pagado, 0)
		FROM cuotas q
		INNER JOIN cuentas_por_cobrar cc ON cc.cuenta_id = q.cuenta_id
		INNER JOIN facturas f ON f.factura_id = cc.factura_id
		WHERE q.cuota_id = @cuota_id;

		IF @estado_factura = 'Anulada'
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La factura está anulada.';
			RETURN;
		END

		IF @saldo <= 0
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'La cuota ya está pagada.';
			RETURN;
		END

		SELECT @saldo_total = SUM(q.monto_cuota - ISNULL(q.monto_pagado, 0))
		FROM cuentas_por_cobrar cc
		INNER JOIN cuotas q ON q.cuenta_id = cc.cuenta_id
		WHERE cc.factura_id = @factura_id;

		UPDATE cuotas
		SET monto_pagado = monto_cuota,
			estado_cuota = 'Pagada',
			fecha_pago = @fecha_pago,
			forma_pago_id = @forma_pago_id
		WHERE cuota_id = @cuota_id;

		INSERT INTO abonos (factura_id, fecha_abono, monto, forma_pago_id, saldo_despues, concepto)
		VALUES (@factura_id, @fecha_pago, @saldo, @forma_pago_id, @saldo_total - @saldo,
				'Cuota ' + CAST(@numero AS VARCHAR(5)));

		INSERT INTO abono_cuotas (abono_id, cuota_id, monto)
		VALUES (SCOPE_IDENTITY(), @cuota_id, @saldo);

		EXEC sp_RecalcularEstadoFactura @factura_id, @fecha_pago;

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'La cuota ' + CAST(@numero AS VARCHAR(5)) + ' quedó saldada.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_ListarAbonosFactura
	@factura_id INT
AS
BEGIN
	SET NOCOUNT ON;

	SELECT a.abono_id,
		   a.fecha_abono,
		   a.concepto,
		   a.monto,
		   ISNULL(fp.nombre_forma_pago, '') AS nombre_forma_pago,
		   a.saldo_despues,
		   a.anulado,
		   CASE WHEN a.anulado = 1 THEN 'Deshecho: ' + ISNULL(a.motivo_anulacion, '') ELSE 'Vigente' END AS estado
	FROM abonos a
	LEFT JOIN formas_pago fp ON fp.forma_pago_id = a.forma_pago_id
	WHERE a.factura_id = @factura_id
	ORDER BY a.abono_id;
END
GO

-- Cuentas por cobrar y cuotas

CREATE OR ALTER PROCEDURE sp_ActualizarCuotasVencidas
AS
BEGIN
	SET NOCOUNT ON;

	DECLARE @hoy DATE = CAST(GETDATE() AS DATE);

	UPDATE cuotas
	SET estado_cuota = 'Vencida'
	WHERE estado_cuota IN ('Pendiente', 'Parcial')
	  AND fecha_vencimiento < @hoy;

	UPDATE cuentas_por_cobrar
	SET estado_cuenta = 'Vencida'
	WHERE estado_cuenta = 'Vigente'
	  AND EXISTS (SELECT 1 FROM cuotas q WHERE q.cuenta_id = cuentas_por_cobrar.cuenta_id
				  AND q.estado_cuota = 'Vencida');
END
GO

-- Reportes

CREATE OR ALTER PROCEDURE sp_ReporteOrdenes
	@desde DATE,
	@hasta DATE,
	@estado_orden_id INT = NULL,
	@servicio_id INT = NULL,
	@cliente VARCHAR(50) = ''
AS
BEGIN
	SET NOCOUNT ON;

	SET @cliente = LTRIM(RTRIM(ISNULL(@cliente, '')));

	SELECT o.orden_id,
		   COALESCE(NULLIF(c.nombre_empresa, ''),
					NULLIF(LTRIM(RTRIM(ISNULL(c.nombre_cliente, '') + ' ' + ISNULL(c.apellido_cliente, ''))), ''),
					o.identificacion_cliente) AS cliente,
		   ISNULL(s.nombre_servicio, 'Sin servicio') AS nombre_servicio,
		   LTRIM(ISNULL(sup.nombre_empleado, '') + ' ' + ISNULL(sup.apellido_empleado, '')) AS supervisor,
		   COALESCE(o.fecha_servicio, o.fecha_solicitud) AS fecha,
		   ISNULL(eo.nombre_estado_orden, 'Sin estado') AS nombre_estado_orden,
		   o.conformidad_cliente,
		   CASE WHEN o.conformidad_cliente IS NULL THEN 'Sin evaluar'
				WHEN o.conformidad_cliente = 1 THEN 'Conforme'
				ELSE 'No conforme' END AS conformidad
	FROM ordenes o
	LEFT JOIN clientes c ON c.identificacion_cliente = o.identificacion_cliente
	LEFT JOIN servicios s ON s.servicio_id = o.servicio_id
	LEFT JOIN empleados sup ON sup.empleado_id = o.supervisor_id
	LEFT JOIN estados_orden eo ON eo.estado_orden_id = o.estado_orden_id
	WHERE COALESCE(o.fecha_servicio, o.fecha_solicitud) BETWEEN @desde AND @hasta
	  AND (@estado_orden_id IS NULL OR o.estado_orden_id = @estado_orden_id)
	  AND (@servicio_id IS NULL OR o.servicio_id = @servicio_id)
	  AND (@cliente = ''
		   OR c.nombre_empresa LIKE '%' + @cliente + '%'
		   OR (c.nombre_cliente + ' ' + c.apellido_cliente) LIKE '%' + @cliente + '%'
		   OR o.identificacion_cliente LIKE '%' + @cliente + '%')
	ORDER BY COALESCE(o.fecha_servicio, o.fecha_solicitud), o.orden_id;
END
GO

-- Días del rango con las horas que se esperan: lunes a viernes 8 horas y sábado 4 (44 horas por semana, jornada diurna de Honduras).
CREATE OR ALTER FUNCTION dbo.fn_DiasLaborales (@desde DATE, @hasta DATE)
RETURNS TABLE
AS
RETURN
(
	SELECT d.fecha,
		   CASE DATEDIFF(DAY, '19000101', d.fecha) % 7
				WHEN 5 THEN CAST(4 AS DECIMAL(4, 1))
				WHEN 6 THEN CAST(0 AS DECIMAL(4, 1))
				ELSE CAST(8 AS DECIMAL(4, 1)) END AS horas
	FROM (SELECT TOP (CASE WHEN @hasta >= @desde THEN DATEDIFF(DAY, @desde, @hasta) + 1 ELSE 0 END)
				 DATEADD(DAY, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1, @desde) AS fecha
		  FROM sys.all_objects a CROSS JOIN sys.all_objects b) d
);
GO

-- Indicador de horas: Cumple (95% o más), Aceptable (75% a 94%), Bajo (menos de 75%) o Sin asistencia.
CREATE OR ALTER FUNCTION dbo.fn_IndicadorHoras (@horas DECIMAL(10, 2), @esperadas DECIMAL(10, 2))
RETURNS VARCHAR(20)
AS
BEGIN
	RETURN CASE WHEN ISNULL(@horas, 0) <= 0 THEN 'Sin asistencia'
				WHEN ISNULL(@esperadas, 0) <= 0 THEN 'Cumple'
				WHEN @horas * 100.0 / @esperadas >= 95 THEN 'Cumple'
				WHEN @horas * 100.0 / @esperadas >= 75 THEN 'Aceptable'
				ELSE 'Bajo' END;
END
GO

-- Asistencia ordenada por empleado y, dentro de cada uno, por fecha.
-- nivel 1 = resumen del empleado en el periodo (horas, esperadas, cumplimiento e indicador); nivel 2 = cada día asistido.
CREATE OR ALTER PROCEDURE sp_ReporteAsistencia
	@desde DATE,
	@hasta DATE,
	@empleado_id INT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	-- Los días que todavía no pasan no cuentan como horas esperadas
	DECLARE @hasta_esperado DATE = CASE WHEN @hasta > CAST(GETDATE() AS DATE) THEN CAST(GETDATE() AS DATE) ELSE @hasta END;
	DECLARE @esperadas DECIMAL(10, 2) = (SELECT ISNULL(SUM(horas), 0) FROM dbo.fn_DiasLaborales(@desde, @hasta_esperado));

	WITH base AS
	(
		SELECT e.empleado_id,
			   LTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')) AS empleado,
			   ISNULL(c.nombre_cargo, 'Sin cargo') AS nombre_cargo
		FROM empleados e
		LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
		WHERE (@empleado_id IS NULL OR e.empleado_id = @empleado_id)
		  AND (e.estado_empleado = 1
			   OR EXISTS (SELECT 1 FROM asistencias a
						  WHERE a.empleado_id = e.empleado_id AND a.fecha_asistencia BETWEEN @desde AND @hasta))
	),
	asis AS
	(
		SELECT a.empleado_id, a.fecha_asistencia, a.hora_entrada, a.hora_salida,
			   CASE WHEN a.hora_entrada IS NOT NULL AND a.hora_salida IS NOT NULL
					THEN CAST(DATEDIFF(MINUTE, a.hora_entrada, a.hora_salida) / 60.0 AS DECIMAL(6, 2))
					ELSE 0 END AS horas
		FROM asistencias a
		WHERE a.fecha_asistencia BETWEEN @desde AND @hasta
	),
	total AS
	(
		SELECT empleado_id, CAST(SUM(horas) AS DECIMAL(10, 2)) AS horas, COUNT(DISTINCT fecha_asistencia) AS dias
		FROM asis
		GROUP BY empleado_id
	)
	SELECT b.empleado_id, b.empleado, b.nombre_cargo,
		   1 AS nivel,
		   CAST('Total del periodo' AS VARCHAR(20)) AS fecha_texto,
		   CAST(NULL AS DATE) AS fecha_asistencia,
		   CAST('' AS VARCHAR(5)) AS hora_entrada,
		   CAST('' AS VARCHAR(5)) AS hora_salida,
		   CAST(ISNULL(t.horas, 0) AS DECIMAL(10, 2)) AS horas,
		   @esperadas AS horas_esperadas,
		   CAST(CASE WHEN @esperadas > 0 THEN ISNULL(t.horas, 0) * 100.0 / @esperadas ELSE 0 END AS DECIMAL(6, 1)) AS cumplimiento,
		   dbo.fn_IndicadorHoras(t.horas, @esperadas) AS indicador,
		   ISNULL(t.dias, 0) AS dias_asistidos
	FROM base b
	LEFT JOIN total t ON t.empleado_id = b.empleado_id

	UNION ALL

	SELECT b.empleado_id, b.empleado, b.nombre_cargo,
		   2,
		   CONVERT(VARCHAR(10), a.fecha_asistencia, 103),
		   a.fecha_asistencia,
		   CONVERT(VARCHAR(5), a.hora_entrada, 108),
		   CONVERT(VARCHAR(5), a.hora_salida, 108),
		   CAST(a.horas AS DECIMAL(10, 2)),
		   CAST(NULL AS DECIMAL(10, 2)),
		   CAST(NULL AS DECIMAL(6, 1)),
		   CAST('' AS VARCHAR(20)),
		   CAST(NULL AS INT)
	FROM base b
	INNER JOIN asis a ON a.empleado_id = b.empleado_id

	ORDER BY empleado, empleado_id, nivel, fecha_asistencia;
END
GO

CREATE OR ALTER PROCEDURE sp_ReporteEmpleados
	@desde DATE,
	@hasta DATE,
	@cargo_id INT = NULL,
	@estado BIT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	-- Los días que todavía no pasan no cuentan como horas esperadas
	DECLARE @hasta_esperado DATE = CASE WHEN @hasta > CAST(GETDATE() AS DATE) THEN CAST(GETDATE() AS DATE) ELSE @hasta END;
	DECLARE @esperadas DECIMAL(10, 2) = (SELECT ISNULL(SUM(horas), 0) FROM dbo.fn_DiasLaborales(@desde, @hasta_esperado));

	SELECT e.empleado_id,
		   LTRIM(ISNULL(e.nombre_empleado, '') + ' ' + ISNULL(e.apellido_empleado, '')) AS nombre_completo,
		   ISNULL(c.nombre_cargo, 'Sin cargo') AS nombre_cargo,
		   CASE WHEN e.estado_empleado = 1 THEN 'Activo' ELSE 'Inactivo' END AS estado,
		   (SELECT COUNT(*)
			FROM orden_empleados oe
			INNER JOIN ordenes o ON o.orden_id = oe.orden_id
			WHERE oe.empleado_id = e.empleado_id
			  AND o.fecha_servicio BETWEEN @desde AND @hasta) AS ordenes,
		   (SELECT COUNT(*)
			FROM asistencias a
			WHERE a.empleado_id = e.empleado_id
			  AND a.fecha_asistencia BETWEEN @desde AND @hasta) AS dias,
		   (SELECT CAST(ISNULL(SUM(CASE WHEN a.hora_entrada IS NOT NULL AND a.hora_salida IS NOT NULL
										 THEN DATEDIFF(MINUTE, a.hora_entrada, a.hora_salida)
										 ELSE 0 END), 0) / 60.0 AS DECIMAL(10, 2))
			FROM asistencias a
			WHERE a.empleado_id = e.empleado_id
			  AND a.fecha_asistencia BETWEEN @desde AND @hasta) AS horas,
		   @esperadas AS horas_esperadas
	INTO #resumen
	FROM empleados e
	LEFT JOIN cargos c ON c.cargo_id = e.cargo_id
	WHERE (@cargo_id IS NULL OR e.cargo_id = @cargo_id)
	  AND (@estado IS NULL OR e.estado_empleado = @estado);

	SELECT empleado_id, nombre_completo, nombre_cargo, estado, ordenes, dias, horas, horas_esperadas,
		   CAST(CASE WHEN horas_esperadas > 0 THEN horas * 100.0 / horas_esperadas ELSE 0 END AS DECIMAL(6, 1)) AS cumplimiento,
		   dbo.fn_IndicadorHoras(horas, horas_esperadas) AS indicador
	FROM #resumen
	ORDER BY nombre_completo;
END
GO

-- Anular una factura
-- Una factura se anula con un motivo. Si es a credito y ya tiene abonos no se puede anular.
-- Al anular, la orden queda libre para facturarse otra vez.
CREATE OR ALTER PROCEDURE sp_AnularFactura
	@factura_id INT,
	@motivo VARCHAR(100),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @tipo VARCHAR(10), @estado VARCHAR(50);

	SELECT @tipo = tipo_pago, @estado = estado_pago FROM facturas WHERE factura_id = @factura_id;

	IF @tipo IS NULL
	BEGIN
		SET @mensaje = 'La factura no existe.';
		RETURN;
	END

	IF @estado = 'Anulada'
	BEGIN
		SET @mensaje = 'La factura ya está anulada.';
		RETURN;
	END

	IF @motivo IS NULL OR LEN(LTRIM(RTRIM(@motivo))) < 5
	BEGIN
		SET @mensaje = 'El motivo de la anulación debe tener al menos 5 caracteres.';
		RETURN;
	END

	IF @tipo = 'Credito'
	AND EXISTS (SELECT 1 FROM cuentas_por_cobrar cc
				INNER JOIN cuotas q ON q.cuenta_id = cc.cuenta_id
				WHERE cc.factura_id = @factura_id AND ISNULL(q.monto_pagado, 0) > 0)
	BEGIN
		SET @mensaje = 'No se puede anular: la factura a crédito ya tiene abonos.';
		RETURN;
	END

	UPDATE facturas
	SET estado_pago = 'Anulada',
		motivo_anulacion = LTRIM(RTRIM(@motivo)),
		fecha_anulacion = CAST(GETDATE() AS DATE)
	WHERE factura_id = @factura_id AND estado_pago = @estado;

	IF @@ROWCOUNT = 0
	BEGIN
		SET @mensaje = 'La factura cambió mientras tanto. Vuelva a abrirla.';
		RETURN;
	END

	SET @resultado = 1;
	SET @mensaje = 'La factura se anuló correctamente.';
END
GO

-- Ajustes de inventario
-- Merma y Perdida descuentan unidades del stock. Conteo fija el stock en lo que se conto.

CREATE OR ALTER PROCEDURE sp_AjustarInventario
	@producto_id INT,
	@tipo_ajuste VARCHAR(10),
	@cantidad INT,
	@motivo VARCHAR(100),
	@resultado INT OUTPUT,
	@mensaje VARCHAR(100) OUTPUT
AS
BEGIN
	SET NOCOUNT ON;
	SET XACT_ABORT ON;

	SET @resultado = 0;
	SET @mensaje = '';

	DECLARE @stock INT, @nuevo INT;

	SELECT @stock = ISNULL(stock, 0) FROM productos WHERE producto_id = @producto_id;

	IF @stock IS NULL
	BEGIN
		SET @mensaje = 'El producto no existe.';
		RETURN;
	END

	IF @tipo_ajuste IS NULL OR @tipo_ajuste NOT IN ('Merma', 'Perdida', 'Conteo')
	BEGIN
		SET @mensaje = 'El tipo de ajuste no es válido.';
		RETURN;
	END

	IF @motivo IS NULL OR LEN(LTRIM(RTRIM(@motivo))) < 5
	BEGIN
		SET @mensaje = 'El motivo debe tener al menos 5 caracteres.';
		RETURN;
	END

	IF @cantidad IS NULL OR @cantidad < 0 OR (@cantidad = 0 AND @tipo_ajuste <> 'Conteo')
	BEGIN
		SET @mensaje = 'La cantidad no es válida.';
		RETURN;
	END

	IF @tipo_ajuste = 'Conteo'
		SET @nuevo = @cantidad;
	ELSE
		SET @nuevo = @stock - @cantidad;

	IF @nuevo < 0
	BEGIN
		SET @mensaje = 'La cantidad es mayor que el stock actual (' + CAST(@stock AS VARCHAR(10)) + ').';
		RETURN;
	END

	IF @nuevo = @stock
	BEGIN
		SET @mensaje = 'El conteo es igual al stock actual. No hay nada que ajustar.';
		RETURN;
	END

	BEGIN TRY
		BEGIN TRANSACTION;

		-- Merma y perdida restan sobre el stock que haya en este momento (una orden pudo usar productos mientras tanto)
		DECLARE @cambio TABLE (stock_antes INT, stock_despues INT);

		IF @tipo_ajuste = 'Conteo'
			UPDATE productos SET stock = @nuevo
			OUTPUT deleted.stock, inserted.stock INTO @cambio
			WHERE producto_id = @producto_id;
		ELSE
			UPDATE productos SET stock = stock - @cantidad
			OUTPUT deleted.stock, inserted.stock INTO @cambio
			WHERE producto_id = @producto_id AND ISNULL(stock, 0) >= @cantidad;

		IF NOT EXISTS (SELECT 1 FROM @cambio)
		BEGIN
			ROLLBACK TRANSACTION;
			SET @mensaje = 'El stock cambió mientras tanto y ya no alcanza. Vuelva a intentarlo.';
			RETURN;
		END

		SELECT @stock = stock_antes, @nuevo = stock_despues FROM @cambio;

		INSERT INTO ajustes_inventario (producto_id, tipo_ajuste, stock_antes, stock_despues, motivo, usuario_id)
		VALUES (@producto_id, @tipo_ajuste, @stock, @nuevo, LTRIM(RTRIM(@motivo)),
				TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT));

		COMMIT TRANSACTION;

		SET @resultado = 1;
		SET @mensaje = 'Ajuste registrado. Stock: ' + CAST(@stock AS VARCHAR(10)) + ' a ' + CAST(@nuevo AS VARCHAR(10)) + '.';
	END TRY
	BEGIN CATCH
		IF @@TRANCOUNT > 0
			ROLLBACK TRANSACTION;

		SET @mensaje = LEFT(ERROR_MESSAGE(), 100);
	END CATCH
END
GO

CREATE OR ALTER PROCEDURE sp_ListarAjustesInventario
	@producto_id INT = NULL
AS
BEGIN
	SET NOCOUNT ON;

	SELECT TOP 200
		   a.ajuste_id,
		   a.fecha_ajuste,
		   p.nombre_producto,
		   a.tipo_ajuste,
		   a.stock_antes,
		   a.stock_despues,
		   a.motivo,
		   ISNULL(u.usuario, '') AS usuario
	FROM ajustes_inventario a
	INNER JOIN productos p ON p.producto_id = a.producto_id
	LEFT JOIN usuarios u ON u.usuario_id = a.usuario_id
	WHERE @producto_id IS NULL OR a.producto_id = @producto_id
	ORDER BY a.ajuste_id DESC;
END
GO

-- Bitácora automática (triggers)
-- Cada INSERT, UPDATE o DELETE sobre estas tablas deja un registro en BITACORAS.
-- El usuario sale de SESSION_CONTEXT('usuario_id'), que la aplicación escribe al abrir cada conexión
-- (ver Conexion.cs). Si el cambio se hace directo en SSMS, usuario_id queda en NULL.
-- Se guarda una fila por instrucción, no una por fila afectada.

CREATE OR ALTER TRIGGER trg_bitacora_CLIENTES
ON clientes
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'clientes',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_LOCACIONES
ON locaciones
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'locaciones',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_EMPLEADOS
ON empleados
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'empleados',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_USUARIOS
ON usuarios
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'usuarios',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_VEHICULOS
ON vehiculos
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'vehiculos',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_ORDENES
ON ordenes
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'ordenes',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_FACTURAS
ON facturas
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'facturas',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_CUENTAS_POR_COBRAR
ON cuentas_por_cobrar
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'cuentas_por_cobrar',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_CUOTAS
ON cuotas
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'cuotas',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_PRODUCTOS
ON productos
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'productos',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_AJUSTES_INVENTARIO
ON ajustes_inventario
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'ajustes_inventario',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_EQUIPOS
ON equipos
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'equipos',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_PROVEEDORES
ON proveedores
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'proveedores',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

CREATE OR ALTER TRIGGER trg_bitacora_COMPRAS
ON compras
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
	SET NOCOUNT ON;

	IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
		RETURN;

	INSERT INTO bitacoras (usuario_id, accion, tabla, equipo_sistema, fecha_bitacora)
	VALUES (TRY_CAST(SESSION_CONTEXT(N'usuario_id') AS INT),
			CASE WHEN EXISTS (SELECT 1 FROM inserted) AND EXISTS (SELECT 1 FROM deleted) THEN 'UPDATE'
				 WHEN EXISTS (SELECT 1 FROM inserted) THEN 'INSERT'
				 ELSE 'DELETE' END,
			'compras',
			LEFT(HOST_NAME(), 50),
			GETDATE());
END
GO

SET NOEXEC OFF;
GO
