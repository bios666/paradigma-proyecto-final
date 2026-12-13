# Sistema de Gestión de Stock y Ventas

Aplicación de escritorio local (Windows y Linux) para administrar productos, stock, ventas, cajas y cuentas
corrientes de un comercio. **Sin base de datos ni Internet**: todo se guarda en archivos JSON locales.

## Estado

| Etapa | Contenido | Estado |
|---|---|---|
| 1 a 3 | Análisis del diagrama, arquitectura, reglas de negocio | Aprobadas |
| 4 | Lógica, almacenamiento JSON, respaldos y pruebas | **Rehecha al estilo del Paradigma OO**: compila y pasan las 314 pruebas |
| 5a | Base de la interfaz Avalonia: arranque, inicio de sesión, primer inicio, Mi cuenta | Compila y abre; falta el recorrido manual |
| 5b | Caja del empleado, Cajas del administrador (clic derecho), Nueva venta con ticket; alta mínima de Empleados y Productos | Compila, 19 pruebas de pantalla; falta tu recorrido manual |
| 5c | Clientes y cuenta corriente (cobrar pagos, ver deudas, compras a mano), «Mis ventas» con cancelación (devolución / fallido / vencido) | Compila, 12 pruebas de pantalla nuevas; falta tu recorrido manual |
| 5d | Historial, reportes (ganancias, fallidos, registro de operaciones), configuración (recargo de tarjeta y copias de seguridad), edición de productos y empleados, corrección de cajas cerradas | Compila, 14 pruebas nuevas; falta tu recorrido manual |
| 6 | Pruebas con la interfaz y correcciones | Pendiente |
| 7 | Publicación Windows x64 y Linux x64 | Pendiente |

```bash
dotnet build StockVentas.slnx
dotnet test  StockVentas.slnx
```

## El código según el Paradigma Orientado a Objetos

El Core sigue los apuntes de la cátedra (no se incluyen en el repositorio): **la lógica vive en los objetos del diagrama**, no en clases
«servicio». Cada objeto guarda su estado en privado y ofrece métodos (su interfaz). El objeto `Comercio` cumple el
papel de la clase «Banco» del apunte: recibe los pedidos de la pantalla y envía mensajes a los demás objetos.

```csharp
// Ejemplo: confirmar una venta (Comercio.ConfirmarVenta) es una cadena de mensajes
carrito.Confirmar(numero, fecha, medioPago, ...);   // la venta queda confirmada
producto.DescontarStock(cantidad);                   // cada producto baja su stock
caja.RegistrarVenta(carrito);                        // la caja guarda la venta
cliente.CargarCompraDeVenta(id, carrito);            // si es a cuenta corriente, suma la deuda
```

| Concepto (apunte / TP) | Dónde está en el código |
|---|---|
| Clase, objeto, instancia | Cada archivo de `Core/Modelos/`. Los objetos se crean con su constructor y nacen válidos (el constructor valida). |
| Encapsulamiento | Todos los atributos tienen `private set` o son campos privados: se leen desde afuera pero no se cambian. La contraseña es un secreto: solo se puede preguntar `VerificarContrasena(...)`. La deuda solo cambia con los métodos de la cuenta corriente. Hay una prueba que lo verifica (`ConceptosOOTests`). |
| Identidad (`Equals`, `GetHashCode`, `==`) | `Persona` (mismo DNI = misma persona) y `Producto` (mismo código). |
| Herencia | `Persona` ← `Cliente`, `Persona` ← `Empleado` ← `Administrador`. |
| Clase abstracta | `Persona` (con la propiedad abstracta `Rol`). |
| Polimorfismo dinámico (`virtual`/`override`) | `Rol`, `MostrarInfo()` y `EsAdministrador` responden distinto en Empleado, Administrador y Cliente. Los permisos se deciden preguntándole al objeto (`usuario.EsAdministrador`). |
| Polimorfismo estático (sobrecarga) | `Comercio.BuscarProducto(long codigo)` / `BuscarProducto(string codigoBarras)`; `Venta.AnadirProducto(producto)` / `AnadirProducto(producto, cantidad)`; `Comercio.CalcularSaldo(dni)` / `CalcularSaldo(dni, desde, hasta)`. |
| Interfaces | `IBuscable` (Producto, Cliente, Empleado: `Coincide(texto)`), `IMostrable` (`MostrarInfo()`), y `IReloj`, `IHasherContrasenas`, `IServicioRespaldo`. |
| Asociación («usa un») | `Comercio` usa un reloj, un hasher y un servicio de copias. `Venta` conoce a su empleado, caja y cliente por DNI o número. |
| Agregación | `Comercio` agrupa empleados, clientes y productos (existen por sí mismos). |
| Composición | `Venta` ◆ `LineaVenta`, `Caja` ◆ `Venta` y `CobroCuenta`, `Cliente` ◆ `MovimientoCuenta`, `Comercio` ◆ `Caja` y bitácora. Las partes las crea el contenedor (constructores `internal`) y se exponen como `IReadOnlyList`. |

> `internal` significa «público solo dentro del proyecto Core». Se usa en los métodos que cambian estado
> (por ejemplo `producto.DescontarStock`) para que únicamente los objetos del Core puedan pedirlos; la pantalla
> tiene que pasar por `Comercio`, que revisa los permisos.

## Estructura

```
StockVentas/
├── src/
│   ├── StockVentas.Core/              Lógica de negocio (no conoce la pantalla ni los archivos)
│   │   ├── Modelos/                   Persona, Empleado, Administrador, Cliente, Producto, Venta, LineaVenta,
│   │   │                              Caja, MovimientoCuenta, EntradaBitacora y Comercio (en 5 archivos partial)
│   │   ├── Contratos/                 Interfaces (IBuscable, IMostrable, IReloj, IHasherContrasenas, IServicioRespaldo)
│   │   ├── Seguridad/                 Hash de contraseñas PBKDF2 y contraseñas de respaldo
│   │   ├── Validaciones/              Excepciones y validaciones
│   │   └── Utilidades/                Cálculos, formato argentino, búsqueda sin acentos, archivo de credenciales
│   ├── StockVentas.Infrastructure/    RepositorioJson (comercio.json), copias .zip, bloqueo, rutas
│   └── StockVentas.Escritorio/        Interfaz Avalonia (MVVM)
└── tests/StockVentas.Tests/           314 pruebas (xUnit): lógica sobre un Comercio en memoria, archivos en disco y los botones de cada pantalla (ViewModels)
```

## Dónde se guardan los datos

| Sistema | Carpeta |
|---|---|
| Windows | `C:\Users\<usuario>\AppData\Local\StockVentas\` |
| Linux | `~/.local/share/StockVentas/` |

Dentro: `datos/comercio.json` (todo el comercio en un solo archivo), `respaldos/` (copias .zip) y `bloqueo.lock`.
Se guardan solo los atributos de cada objeto (`[JsonInclude]`); lo que se calcula (precio final, totales) no se guarda.
**Cambio de formato:** los 8 archivos JSON de la versión anterior ya no se leen. Como el sistema todavía no se usó con
datos reales, no hay migración.

## Cómo se evita perder o corromper datos

1. **Guardado seguro.** El archivo nuevo se escribe completo en `comercio.json.tmp`, se fuerza a disco y recién
   después reemplaza al original. Si el programa se corta a mitad, el original queda intacto (el `.tmp` se descarta).
2. **Validar antes de cambiar.** Cada método valida todo antes de modificar el estado, así un error no deja una
   venta a medias. Si falla el guardado, se descartan los cambios en memoria volviendo a leer el archivo.
3. **Archivo vacío o dañado**: no se pisa; se informa y se ofrece restaurar una copia.
4. **Copias de seguridad** `.zip`: automática una vez por día, antes de cancelar una venta, cerrar caja, corregir
   una caja y restaurar; el empleado puede hacer la de su turno. Se conservan las últimas 30.
5. **Instancia única**: un archivo de bloqueo impide abrir dos ventanas sobre los mismos datos.

## Del diagrama al código

| Diagrama | Código |
|---|---|
| `Persona`, `Cliente`, `Empleado`, `Administrador` | `Modelos/` (herencia respetada; `Persona` abstracta) |
| `Cliente.anadirDeuda / restarDeuda` | `Cliente.AnadirDeuda / RestarDeuda` (privados: se usan desde `Pagar`, `CargarCompra…`) |
| `Producto` (+ `precioFinal`) | `Producto.PrecioFinal` (se calcula; no se guarda) |
| `Venta.anadirProducto / eliminarProducto / anadirCantidad` | Mismos métodos en `Venta` |
| `Empleado.registrarVenta`, `Caja.registrarVenta` | `Comercio.ConfirmarVenta` → `Caja.RegistrarVenta` |
| `Empleado.cancelarVenta` | `Comercio.CancelarVenta` → `Venta.Cancelar` |
| `Empleado.abrirCaja / cerrarCaja`, `Caja.abrir` | `Comercio.AbrirCaja / CerrarCaja` (cada empleado, la suya); el constructor de `Caja` la abre |
| `Caja.calcularSaldo` | `Caja.CalcularSaldo` y `Comercio.CalcularSaldo(dni, …)` |
| `Caja.eliminarDelCarrito` | `Venta.EliminarProducto` |
| `Caja.metodoDePago` | `MedioPago` + `Comercio.CalcularResumen / ConfirmarVenta` |
| `Caja.ticketVenta` | `Comercio.TicketVenta` → `Venta.GenerarTicket` |
| `Empleado.consultarCuenta / modificarCuentaCorriente` | `Comercio.ConsultarCuenta / RegistrarPago` |
| `Administrador.anadir/borrar/modificarEmpleado` | `Comercio.AnadirEmpleado / BorrarEmpleado / CambiarContrasenaEmpleado` |
| `Administrador.anadir/borrar/modificarProductos` | `Comercio.AnadirProducto / BorrarProducto / ModificarProducto` |
| `Administrador.modificarCaja` | `Comercio.ModificarCaja` → `Caja.Modificar` |

### Decisiones (para revisar)
- **`Comercio` como objeto coordinador** (como «Banco» en el apunte), en lugar de clases servicio.
- **Un solo archivo** `comercio.json`: el comercio se guarda entero, así una venta nunca queda guardada a medias.
- **La caja guarda los cobros de deuda** (`CobroCuenta`) para poder calcular su saldo sola; el cliente guarda el
  mismo pago en su cuenta corriente.
- **Los productos fallidos no tienen archivo propio**: la lista se arma desde las ventas canceladas como «Fallido».
- **Cuenta corriente**: las compras cargadas a mano por el administrador se pueden modificar y anular; las que vienen
  de una venta se corrigen cancelando la venta. No se anula una compra si el cliente ya pagó una parte.
- **Ganancias** = ventas vigentes − su costo − costo de lo cancelado como «Vencido». El recargo no es ganancia.
- **El administrador solo tiene contraseña** (sin nombre, apellido, DNI ni usuario). Se define una única vez en el
  primer inicio y se entra con «Entrar como administrador» en la pantalla de inicio. Sigue heredando de `Empleado`
  (como en el diagrama), con un nombre fijo «Administrador» y DNI 0. Conserva 2 contraseñas de respaldo **reutilizables**
  para recuperar el acceso. La contraseña y los códigos se guardan solos en un único `credenciales.txt` en el
  Escritorio (se reemplaza si se generan códigos nuevos).
- **Bitácora y lista de fallidos**: solo las ve el administrador. El bloqueo por intentos fallidos está en memoria.
- **Para la pantalla (Etapa 5b):** al confirmar, el carrito se convierte en la venta. Si el guardado falla, la
  pantalla debe armar un carrito nuevo con los mismos productos.
- En Linux, una aplicación self-contained necesita la librería ICU para la búsqueda sin acentos (Etapa 7).

## Pantallas de la Etapa 5b

| Pantalla | Quién | Qué hace |
|---|---|---|
| **Caja** (`CajaViewModel`) | Empleado | Abre la caja con un monto inicial, muestra el saldo (`Caja.CalcularSaldo`) y la cierra con el efectivo contado, avisando si sobra o falta. No deja cerrar con una venta sin confirmar. |
| **Nueva venta** (`NuevaVentaViewModel`) | Empleado | Busca productos (nombre, categoría, código; con lector de código de barras + Enter se agrega solo), arma el carrito (+1 / Quitar / Vaciar), elige el medio de pago (recargo de tarjeta, vuelto en efectivo, cliente en cuenta corriente elegido de la lista) y confirma. Al confirmar muestra el ticket y permite guardarlo como `.txt`; las ventas en cuenta corriente no generan comprobante de pago (se avisa en la pantalla cuánto debe el cliente). |
| **Cajas** (`CajasViewModel`) | Administrador | «Historial de cajas»: las cajas que cerraron los empleados (ver 5d). Ya no abre ni cierra cajas: lo hace cada empleado con la suya. |
| **Empleados** | Administrador | Alta, edición y baja de empleados (ver 5d). |
| **Productos** | Administrador | Pestañas Listado, Dar de Alta, Dar de Baja, Modificar y Restock (ver «Productos con pestañas»). |

## Pantallas de la Etapa 5c

| Pantalla | Quién | Qué hace |
|---|---|---|
| **Clientes** (`ClientesViewModel`) | Empleado y administrador | Lista con búsqueda (nombre, apellido o DNI), total adeudado y la cuenta de cada uno con sus movimientos. El empleado solo cambia la deuda: con su caja abierta cobra entregas de dinero, que entran como efectivo en su caja. Solo el **administrador** da de alta clientes; también registra entregas de dinero (no tiene caja: solo baja la deuda y queda en el registro de operaciones) y da de baja a clientes sin deuda. |
| **Mis ventas** (`VentasViewModel`) | Empleado | Sus ventas, de la más nueva a la más vieja, con «Ver ticket» (menos las de cuenta corriente, que no tienen comprobante). Las de su caja abierta se pueden cancelar eligiendo el motivo: **Devolución** (el stock vuelve), **Fallido** (no vuelve y va a la lista de fallidos) o **Vencido** (no vuelve y su costo se resta de las ganancias). Si era a cuenta corriente, se resta de la deuda del cliente. |

## Pantallas de la Etapa 5d (administrador)

| Pantalla | Qué hace |
|---|---|
| **Historial** (`HistorialViewModel`) | Todas las ventas, de la más nueva a la más vieja, con filtros por período (día/mes/año, botones «Hoy», «Este mes», «Todo»), por quién vendió (también empleados dados de baja) y por estado (vigentes / canceladas). Muestra el total de las vigentes y el ticket de cualquier venta. Lista hasta 200. |
| **Reportes** (`ReportesViewModel`) | Para un período (arranca en «este mes»): ganancias (ventas sin recargo − costo de lo vendido − costo de los vencidos); los 10 productos **más vendidos** con unidades e importe (`Comercio.VentasPorProducto`); los 10 **menos vendidos** (incluye los que no se vendieron); **productos fallidos**; **devoluciones** (qué volvió al stock, de qué venta y quién la había hecho); **ventas canceladas** con motivo y nota (`Comercio.VentasCanceladas`, por fecha de cancelación); **productos sin vender ya vencidos** (hoy, con su costo: `Comercio.ProductosVencidosSinVender`); y el registro de operaciones. |
| **Configuración** (`ConfiguracionViewModel`) | Cambia el recargo por pagar con tarjeta. Lista las copias de seguridad con su motivo en palabras, hace una copia en el momento y restaura una (con confirmación; antes guarda una copia del estado actual y después vuelve a armar la sesión con los datos restaurados: `Contenedor.RestaurarCopia`). |
| **Productos** | «Modificar Producto» carga el producto elegido en el formulario (todo menos el stock, que cambia vendiendo o con «Restock») y «Confirmar Modificación» le envía `ModificarProducto`. |
| **Empleados** | «Editar» abre un panel con nombre, apellido, usuario y una contraseña nueva opcional (sin horas trabajadas ni sueldo). `Comercio.ModificarEmpleado` valida todo antes de cambiar nada. El DNI no cambia. |
| **Cajas** | «Historial de cajas»: las últimas 30 cajas cerradas con su diferencia. «Corregir» permite cambiar el monto inicial y el efectivo contado, con motivo obligatorio; se recalcula la diferencia, se hace una copia antes y queda en el registro de operaciones (`ModificarCaja`). En la lista se ve qué monto se corrigió y cómo quedó («Efectivo contado: antes $ 9.800,00 → ahora $ 10.000,00»). |

Al abrir un panel de edición, corrección o cancelación desde la lista, la pantalla vuelve arriba para que se vea
(`Soporte/Desplazamiento`). Las fechas se escriben a mano como día/mes/año y se leen con `Entradas.TryFecha`.
Las secciones están en el menú vertical de la izquierda.

### Diseño estilo Mercado Libre

Toda la interfaz sigue el estilo de Mercado Libre (`Estilos/Tema.axaml`):
- **Menú vertical a la izquierda**, color `#141223` con letras blancas: usuario, ícono ⚠️ del
  administrador, las secciones (la elegida, en azul) y «Cerrar sesión» abajo. Si no entran, el menú se desplaza.
- **Fondo gris claro** (`#EDEDED`) y **tarjetas blancas** con esquinas de 6 px y sombra suave; las pantallas quedan
  centradas en una columna de 1180 px.
- **Botones:** principal azul `#3483FA` (`confirmar`), secundario celeste con letras azules (`navegar`), neutro gris
  claro (`neutro`) y rojo para acciones peligrosas (`peligro`). Campos con borde gris que se pone azul al escribir.
- Verde `#00A650` para lo que salió bien y rojo `#F23D4F` para errores. El azul de acento de Fluent (casillas,
  selección) es el mismo azul.

**Inicio de sesión** (4 pantallas, como los bocetos): fondo azul oscuro con franjas diagonales (`Views/FondoIngreso`,
dibujado con degradados, sin imagen), tarjeta gris `#B9B8BE` con marco `#141223` y esquinas redondeadas, «Inicio de
Sesión» arriba y el perfil en azul; campos y botones redondeados (`pildora`), con el texto de ayuda adentro del campo.
El primer inicio (contraseña del administrador) usa el mismo fondo y tarjeta.
1. **Inicio de Sesión** (`InicioSesionViewModel`): «Inicio de Perfil» y dos botones, **Administrador** (azul) y **Empleado** (verde).
2. **Inicio de Sesión → Administrador** (`IngresoAdministradorViewModel`): contraseña y «Entrar»; «Olvidé la Contraseña» y «← Atrás».
3. **Inicio de Sesión → Administrador → Recuperación** (`RecuperarViewModel`): «Clave de Recuperación» (una contraseña de
   respaldo de `credenciales.txt`) y «Entrar» (`Comercio.VerificarCodigoRecuperacion`, que no cambia nada y cuenta los
   intentos fallidos). Si es válida, en la misma tarjeta se elige la contraseña nueva y se entra («Guardar y entrar»).
4. **Inicio de Sesión → Empleado** (`LoginViewModel`): usuario, contraseña, «Entrar» y «← Atrás».

Cerrar la sesión vuelve a la pantalla 1. Los botones son azul `#3352C0` (Administrador) y verde `#0B7552` (Empleado y
Entrar), con letras blancas con sombra.

**Ícono ⚠️:** muestra en rojo cuántas advertencias son **nuevas**. Adentro, «Marcar como visto» las da por vistas y el
número vuelve a 0 hasta que pase algo nuevo (`Comercio.MarcarAdvertenciasVistas` / `ContarAdvertenciasNuevas`).
El Administrador recuerda hasta cuándo vio los eventos y qué avisos de vencimiento ya vio, y queda guardado en el
archivo. Las advertencias siguen en la lista, sin la marca «NUEVA». Si un producto «por vencer» pasa a «vencido»,
vuelve a contar como nuevo.

### Pantalla «Ventas» y menú del empleado (como el dibujo)

- **Menú del empleado:** «Empleado ▾» (abre Mi cuenta), su nombre y la fecha; secciones **Caja**, **Ventas** y
  **Cuentas Corrientes** (la pantalla de Clientes); «Cerrar Sesión» abajo con su ícono. La sección elegida se ve en
  una pestaña gris clara con letras azules.
- **Ventas** (`VentasPantallaViewModel`) tiene tres pestañas: **Registrar Venta**, **Historial de Ventas** (las propias,
  con su ticket; `ModoVentas.Historial`) y **Cancelar Venta** (solo las de la caja abierta; `ModoVentas.Cancelar`).
- **Registrar Venta:** tarjeta «Detalle» con la barra de búsqueda («Descripción o Código de Barras»). Al escribir aparecen
  las coincidencias; al elegir una (o al escanear el código de barras y Enter) se abre el **panel del producto** con
  Producto, Precio Unitario, Cantidad y Precio por Cantidad. Al aceptarlo, el producto queda en la lista debajo de la
  lupa (cantidad, precio unitario, precio por cantidad, +1 y ✕). Tarjeta «Pago»: Medio de Pago, TOTAL, Subtotal, Entrega
  y Vuelto (solo efectivo); para cuenta corriente se elige el cliente. Botón verde «Registrar Venta».
- **Medios de pago:** Efectivo, Débito, Tarjeta de crédito, Transferencia, QR y Cuenta corriente. Solo **tarjeta de
  crédito** y **QR** pueden tener recargo, y cada uno se configura aparte en Configuración (`Comercio.CambiarRecargo`).
  La caja suma por separado lo vendido con débito y con QR (`SaldoCaja.VentasDebito` / `VentasQR`).

### Ajustes de listas, correcciones y contraseñas

- **Sin números en las listas:** las ventas (Historial del administrador y «Historial de Ventas» / «Cancelar Venta» del
  empleado) y las cajas cerradas se identifican por **fecha y hora** (`FilaVenta.Titulo`, `FilaCajaCerrada.Titulo`); los
  mensajes de cancelación y de corrección también. El ticket conserva su número de venta.
- **Motivo de la corrección de una caja:** `Caja.MotivoCorreccion` y `Caja.FechaCorreccion` guardan la **última**
  corrección (cada una nueva reemplaza la anterior) y se ven en el historial de cajas, junto con los montos de antes
  (`Caja.MontoInicialAntesCorreccion` / `EfectivoContadoAntesCorreccion`). El registro de operaciones sigue guardando todas.
- **Contraseñas:** el empleado ya no tiene «Mi cuenta»; `Comercio.CambiarContrasena` es solo para el administrador. La
  contraseña de un empleado la cambia el administrador desde «Empleados».
- **Historial de Ventas del empleado:** sin el texto «Ventas vigentes…».
- **Categorías unificadas** (`Utilidades/Categorias`): una categoría escrita a mano que se parece a una de la lista (sin
  acentos, en singular o con una letra distinta, como «Embutido» o «Panaficado») se guarda como la de la lista
  («Embutidos», «Panificados»). Los datos viejos se arreglan solos al abrir el programa
  (`Comercio.ActualizarDatosAnteriores`) y queda anotado en el registro de operaciones.
- **Advertencias:** ordenadas de la más vieja a la más nueva según la fecha que muestran (vencimiento o fecha del hecho), y
  el recuadro es más ancho (`FlyoutPresenter.advertencias`) para que el texto no quede cortado.

### Ejecutables para Windows y Linux, e ícono

`./publicar.sh` genera todo en `publicar/` (o por separado: `./publicar-windows.sh` y `./publicar-linux.sh`):

| Archivo | Para qué |
|---|---|
| `publicar/windows/StockVentas.exe` | Windows 10/11 de 64 bits. Un solo archivo, con el ícono adentro. |
| `publicar/windows/StockVentas-Instalador.exe` | El mismo `.exe` con instalador (NSIS): lo copia a `%LOCALAPPDATA%\Programs\StockVentas`, sin pedir administrador, con accesos en el Escritorio y el menú Inicio y desinstalador en Configuración → Aplicaciones. |
| `publicar/linux/StockVentas` | Cualquier Linux de 64 bits. Un solo archivo (necesita permiso de ejecución). |
| `publicar/linux/stockventas_<versión>_amd64.deb` | Debian, Ubuntu, Mint: instala en `/opt/stockventas`, con acceso en el menú, ícono y el comando `stockventas`. |

Todos son **autocontenidos** (`dotnet publish --self-contained -p:PublishSingleFile=true`): traen .NET y las bibliotecas
de Avalonia adentro, así que no hay que instalar nada más. No se recorta código porque el guardado en JSON usa reflexión.
Cada uno va con su `LEEME.txt` (`LEEME-Windows.txt`, `LEEME-Linux.txt`). La versión sale de `<Version>` del proyecto.
Los datos no quedan junto al programa sino en `%LOCALAPPDATA%\StockVentas` (Windows) o `~/.local/share/StockVentas`
(Linux) (`RutasApp`), así que actualizar el programa no borra nada.

**Aviso «Windows protegió su PC» (SmartScreen):** el `.exe` no está firmado y, al descargarlo, el navegador le agrega la
marca «vino de Internet» (`Zone.Identifier`). Mientras el archivo tenga esa marca, SmartScreen avisa **cada vez** que se
abre. Por eso para Windows se recomienda el **instalador**: avisa una sola vez (al abrir el instalador) y el programa que
copia a la PC no lleva la marca, así que después abre sin aviso. El instalador se arma con NSIS
(`empaquetado/windows/stockventas.nsi`, hace falta `sudo apt install nsis`); `publicar-windows.sh` lo genera si encuentra
`makensis` (se puede indicar otro con la variable `MAKENSIS`). El desinstalador borra el programa y los accesos, pero no
`%LOCALAPPDATA%\StockVentas`. Con el `.exe` suelto, el aviso se saca con clic derecho → Propiedades → «Desbloquear».
Firmar el `.exe` no se hizo: el certificado se paga por año y, aun firmado, SmartScreen avisa hasta que gana reputación.

**Ícono:** el original está en `empaquetado/icono-original.png`. A partir de él se generaron (fondo transparente, recortado,
centrado en un cuadrado) `src/StockVentas.Escritorio/Recursos/icono.ico` (el del `.exe`, `ApplicationIcon`),
`Recursos/icono.png` (el de las ventanas) y `empaquetado/iconos/stockventas-<tamaño>.png` (los del menú de Linux).
El acceso del menú es `empaquetado/linux/stockventas.desktop`.

### Ventana del administrador, ojo en las contraseñas y salidas de dinero

- **Botón «Administrador»** en el menú del empleado (arriba de «Cerrar Sesión»): abre una **segunda ventana**
  (`Soporte/VentanaAdministracion`) sin cerrar la sesión del empleado. Tiene su propio `ContextoApp` y su propia `Sesion`
  sobre el mismo `Contenedor` (los mismos datos), empieza en «Inicio de Sesión → Administrador» y, al cerrar la sesión o
  tocar «Atrás», se cierra (`MainWindowViewModel` con `soloAdministracion: true`). Hay una sola a la vez: si ya está
  abierta, se la trae al frente. Desde esa ventana no se restauran copias de seguridad (reemplazarían los datos mientras
  el empleado sigue trabajando).
- **Ojo en las contraseñas:** todos los campos de contraseña llevan la clase `contrasena` (`Estilos/Tema.axaml`): un ojo
  al final del campo que, con un clic, muestra la contraseña sin censura (`TextBox.RevealPassword`) y con otro la oculta.
- **Salidas** (`SalidasViewModel`, debajo de «Cuentas Corrientes» en el menú del empleado): con la caja abierta, se
  registra un retiro de efectivo con **monto y motivo** (`Comercio.RegistrarSalida` → `Caja.RegistrarSalida`; se confirma
  antes). Las salidas son parte de la caja (`SalidaCaja`, composición), se restan del efectivo que debería haber
  (`SaldoCaja.SalidasDinero`), no se puede sacar más de lo que hay y quedan en el registro de operaciones. En «Caja» se ve
  la línea «Salidas de dinero» y en el **historial de cajas** del administrador, cada caja cerrada muestra sus salidas
  con fecha, motivo y monto. Las cajas guardadas antes no tienen salidas (no hace falta migrar).

### Pedidos del 01/12/2026

- **Stock mínimo** (`Producto.UmbralPocoStock`, ahora `decimal`): se escribe al dar de alta y al modificar un producto
  (unidades enteras o kg con decimales; 5 si no se cambia). Cuando el stock llega a esa cantidad o menos, aparece una
  alerta en **⚠️ Advertencias** («Producto con poco stock» o, si no queda nada, «Producto sin stock», que es grave).
  Cuentan como advertencias nuevas hasta «Marcar como visto» (`Producto.ClaveAvisoStock`).
- **Solo el administrador crea clientes** (`Comercio.AnadirCliente`). El empleado solo cambia la deuda: vende a cuenta
  corriente y cobra entregas de dinero. En «Ventas» ya no se puede crear un cliente.
- **La contraseña no distingue mayúsculas de minúsculas** (empleados y administrador): se guarda y se compara en minúsculas.
  Las contraseñas guardadas por la versión anterior sirven tal como se escribieron y se actualizan solas la primera vez que
  se entra con ellas (`Empleado.ActualizarContrasenaAnterior`).
- **Sin comprobante de pago en cuenta corriente:** al registrar la venta no se abre el ticket, y en los historiales no
  aparece «Ver ticket» para esas ventas (`Venta.TieneComprobante`, `Comercio.TicketVenta` lo rechaza).
- **Corrección de cajas con detalle:** se ve el monto que se corrigió y el actualizado (antes → ahora).
- **Entrega de dinero del administrador** en «Clientes» (`Comercio.RegistrarPago` con el administrador): baja la deuda, no
  entra en ninguna caja y queda en el registro de operaciones.
- **Fechas con barras automáticas** (dd/mm/aaaa) en vencimiento, restock, historial y reportes (`Entradas.MascaraFecha`).
- **Dar de baja, Modificar y Restock muestran la lista de productos disponibles** para elegir.
- **Empleados:** se quitaron «Horas trabajadas» y «Último sueldo pagado» de la pantalla (los atributos del diagrama
  siguen en `Empleado`).

### Productos con pestañas, unidad de medida y precios y promociones

- **Productos** (`ProductosViewModel`), como los dibujos: título con su barrita, buscador «Descripción o Código de Barras»
  y pestañas **Listado**, **Dar de Alta Producto**, **Dar de Baja Producto**, **Modificar Producto** y **Restock**.
  - *Listado:* Descripción, Precio Venta, Precio Costo, Cant. Disponible y Código, con filtro por **Categoría**. Va en orden
    alfabético y, entre productos del mismo nombre, de la medida menor a la mayor (`Utilidades/OrdenProductos`: «Coca Cola
    500 Ml», «1.5 Lts», «2.25 Lts», «3 Lts», después «Coca Cola Retornable…»). Entiende ml, cc, l, lts, g, gr, kg.
  - *Dar de Alta / Modificar:* Descripción, Código de Barras, Proveedor, Fecha de Vencimiento; Unidad de medida, precio de
    costo, margen y precio de venta (enlazados); Categoría (lista fija: Embutidos, Panificados, Higiene, Almacén, Bebidas,
    Golosinas, Cigarrillos, Cotillón, Librería, Bazar, más las que ya usen otros productos), Marca, stock inicial, **stock
    mínimo** (para la alerta de poco stock) y días de aviso. Para modificar, se elige el producto de la lista.
  - *Dar de Baja:* se elige el producto de la lista de productos disponibles (el buscador de arriba la filtra), se ven
    Descripción, Código de Barras y Proveedor, y se confirma. «← Elegir otro producto» vuelve a la lista.
  - *Restock:* se elige el producto de la lista, o se escribe la descripción o el código de barras. Si existe dice «Producto encontrado» y pide Cantidad,
    Precio de costo y Fecha de Vencimiento (si cambia el costo avisa el precio de venta nuevo, con el mismo margen). Si no
    existe dice «Producto NO registrado» y ofrece ir a «Dar de Alta Producto» con lo escrito.
- **Unidad de medida** (`Producto.UnidadMedida`: `Unidad` o `Kg`). Por kg, el precio es por kilo, el stock se cuenta en kg
  (con decimales) y las etiquetas dicen «por kg». El **precio por gramo** (`Producto.PrecioPorGramo` = precio por kg / 1000)
  **no se guarda**: se calcula, igual que el precio final, así nunca puede quedar desactualizado respecto del precio por kg.
  Las cantidades (`Producto.Cantidad`, `LineaVenta.Cantidad`) pasaron de `int` a `decimal`; por unidad siguen siendo enteras
  (`Producto.AceptaCantidad`).
- **Panel de la venta:** el campo Cantidad acepta solo números (`Entradas.SoloNumeros`) y tiene un sufijo fijo: «u» por
  unidad (enteros mayores a 0) o «gr» por kg (gramos mayores a 0, con coma decimal). «Agregar a la venta» se deshabilita si la
  cantidad no es válida. Precio por cantidad: unidades × precio, o gramos × precio por gramo. El precio unitario de un
  producto por peso se ve como «$ 1.950,00 / kg» y en la lista la cantidad como «3 u» o «250 gr». Los importes de las
  líneas no se redondean; se redondea el total de la venta (lo que se cobra) y todo lo que se muestra.
- **Precios y promociones** (`PreciosPromocionesViewModel`, nuevo en el menú del administrador): tabla con Código, Nombre,
  Categoría, Precio, Promo y Precio final. Promoción (descuento %) del producto elegido (`Comercio.AplicarPromocion`; el
  precio que se cobra es `Producto.PrecioConPromocion` y la venta guarda el % en `LineaVenta.PorcentajePromocion`), «Quitar
  todas las promociones» y **ajuste de precios por categoría** (± %): cambia el precio de venta, el costo queda igual y se
  recalcula el margen; si algún producto quedaría por debajo de su costo no se ajusta ninguno, y antes se hace una copia.
- **Datos:** no hace falta migración. Los productos y ventas guardados sin estos campos se leen como «por unidad» y sin
  promoción (son los valores por defecto), y las cantidades enteras del archivo se leen como decimales.

### El administrador no vende ni tiene caja

- **Menú del administrador:** Inicio, Cajas, Historial, Reportes, Clientes, Empleados, Productos, Configuración y Mi
  cuenta. Ya no tiene «Ventas» ni «Mi caja», y en «Clientes» no aparece «Cobrar un pago».
- **Regla en el Core (POLIMORFISMO):** `Empleado.PuedeVender` responde `true` y `Administrador` lo redefine con `false`.
  `Comercio.ExigirVendedor` lo pregunta antes de abrir o cerrar una caja, vender, cancelar una venta o cobrar un pago.
  `AbrirCaja(usuario, monto)` y `CerrarCaja(usuario, contado)` operan siempre la caja de quien los pide.
- **«Cajas» es solo el «Historial de cajas»:** las cajas cerradas con su diferencia y «Corregir». Se quitaron la lista
  de empleados con casillas y la apertura y el cierre de varias cajas a la vez (`AbrirCajas` / `CerrarCajas`).
- **Datos de antes:** si en el archivo quedó una caja abierta del administrador, al abrir el programa se cierra sola con el
  efectivo esperado (sin diferencia), se guarda y queda en el registro de operaciones
  (`Comercio.CerrarCajasDelAdministrador`).
- **Título de la caja del empleado:** «Caja [nombre del empleado] abierta el [fecha] - [hora]», por ejemplo
  «Caja Juancho Peralta abierta el 23/11/2026 - 18:34». Al cerrarla dice «Caja cerrada.» y si sobra o falta.
- **Sin logo** en el menú del administrador.

### Cambios pedidos después de la 5d

- **Precio final en «Nuevo producto»:** costo, margen y precio final están enlazados. Si se escribe el margen, el precio
  final se calcula; si se escribe el precio final, se calcula el margen (manda el último que se escribió). Debajo se ve la
  ganancia por unidad. El margen calculado se guarda completo (`Calculo.MargenPara`, 10 decimales) para que el precio
  final quede exactamente como se escribió. El precio final tiene que ser mayor que el costo.
- **Días de aviso antes del vencimiento** por producto (`Producto.DiasAvisoVencimiento`, 7 si no se indica otro). Cada
  producto sabe si `EstaVencido` (ya pasó el día de vencimiento) o `EstaPorVencer` (está dentro de sus días de aviso).
  En la lista de productos se muestra en rojo.
- **«⚠️ Advertencias»** ahora también muestra los productos con stock vencidos o por vencer (`Comercio.AvisosDeVencimiento`)
  y cada venta de un producto vencido con **quién lo vendió**: la venta se permite, pero queda registrada
  (`Comercio.AccionVentaVencido`). El botón se resalta si hay algo grave (vencido, venta de vencido o ingreso bloqueado).
- **«Historial de cajas»:** título arriba de la lista de cajas cerradas, en «Cajas».
- **Ticket:** ya no muestra «Atendió» ni «Cliente» (`Venta.GenerarTicket()` no recibe nombres). El recargo de tarjeta
  sigue apareciendo como antes.

### Cambios pedidos después de la 5c

- **No se cierra la sesión con la caja abierta.** «Cerrar sesión» muestra un error («Primero cerrá tu caja») y lleva a la
  pantalla de la caja. Lo mismo pasa si se cierra la ventana con la X; solo se deja cerrar si se apaga la computadora.
- **Solo se venden productos cargados:** se buscan en la lista o con el lector.
  Los productos sin stock aparecen con «Sin stock: no se puede vender» y el botón «Agregar» desactivado.
- **Productos con fecha de vencimiento** (opcional), escrita como día/mes/año (`31/12/2026` o `31/12/26`). Se ve en la lista
  de productos como «Vence 31/12/2026». Al escribir una fecha las barras se ponen solas (`Soporte/MascaraFecha`).

El carrito vive en la sesión (`Sesion.Carrito`): se conserva al cambiar de pantalla y se pierde al cerrar sesión (avisa antes).
Si falla el guardado al confirmar una venta, no queda registrada: se vuelve a leer el archivo y se arma un carrito nuevo
con los mismos productos para reintentar. Los montos se escriben a mano en cualquier formato (`1500`, `1.500,50`, `$ 1.500`)
y se leen con `Entradas.TryMonto`.

## Interfaz (Etapa 5a): `StockVentas.Escritorio`

Proyecto Avalonia **12.1.5** con MVVM (CommunityToolkit.Mvvm 8.4.0). Incluye:
arranque con control de instancia única y de archivos dañados (con opción de restaurar la copia más reciente),
primer inicio (contraseña del administrador, contraseñas de respaldo y `credenciales.txt` guardado solo en el Escritorio), inicio de sesión de empleados, entrada a la administración solo con contraseña, recuperación del administrador, marco con barra superior, pantalla de inicio y «Mi cuenta».

Cada pantalla le envía mensajes al `Comercio` con `Contenedor.Ejecutar(c => c.Metodo(...))`, que después guarda el archivo.

```bash
dotnet run --project src/StockVentas.Escritorio
```

Para probar sin tocar los datos reales, indicá otra carpeta antes de ejecutar (en cmd de Windows):

```bat
set STOCKVENTAS_DIR=C:\temp\sv-prueba
dotnet run --project src/StockVentas.Escritorio
```

Notas de Avalonia 12: bindings compilados por defecto (cada vista declara `x:DataType`); se omite `Avalonia.Diagnostics`
(eliminado en la 12); no se usa DataGrid (las listas serán `ItemsControl`/`ListBox` con filas grandes).
