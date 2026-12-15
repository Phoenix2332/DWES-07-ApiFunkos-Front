# DWES-07-ApiFunkos-Front

Tienda de Funkos (**FunkoVerse**) para la Práctica 3 de Entorno Servidor, construida
en sus dos visiones sobre la misma capa de negocio compartida (`FunkoApp.Shared`).

## Cómo se ejecuta

```bash
dotnet restore
dotnet build

# Visión Razor Pages → http://localhost:5044
dotnet run --project FunkoApp/FunkoApp.RazorPages

# Visión MVC → http://localhost:5045
dotnet run --project FunkoApp/FunkoApp.Mvc
```

La base de datos es EF Core **InMemory** (la persistencia de laboratorio que pide el
enunciado): en Development se siembra el catálogo de ejemplo en cada arranque.

## Caché HTTP y compresión (tareas 13 y 14, puntos 21-22)

Las dos visiones registran los concerns de rendimiento de `FunkoApp.Shared`
(`CacheConfig`, `OutputCacheConfig` y `CompressionConfig`):

- **Caché de valores:** `IPrecioService`/`PrecioService` calcula el precio con IVA de la
  ficha con `IMemoryCache` y `GetOrCreateAsync`, con caducidad de 10 segundos. La ficha
  pinta su línea de contadores (`peticion N | calculos: M`): dos peticiones se ven como
  un solo cálculo.
- **Caché de salida:** la política nombrada `funkos` (60 segundos, **etiqueta `funkos`** y
  variación por la cabecera `Cookie`) se aplica al catálogo público, a la ficha pública y
  al endpoint `GET /api/catalogo`. Cada navegador tiene su propia entrada porque las
  páginas pintan datos del visitante (carrito, sesión e identidad).
- **Invalidación al escribir:** toda escritura del catálogo (alta, edición, baja,
  recuperación e imagen) vacía la etiqueta con `IOutputCacheStore.EvictByTagAsync`, de modo
  que el listado refleja el cambio al instante sin esperar a la caducidad. Un formulario
  rechazado no la toca: la respuesta guardada sigue siendo cierta.
- **Response Caching:** el endpoint público publica `Cache-Control: public, max-age=60`.
  El `ResponseCacheAttribute` es un filtro de MVC y en un endpoint mínimo no se ejecuta,
  así que la cabecera se escribe en el handler.
- **Compresión:** Brotli y gzip con nivel `Fastest`, también en HTTPS y con `application/json`
  incluido. El middleware va lo más arriba para comprimir también lo que sale de la caché.

Ojo con el `TempData` del `_Layout`: leerlo en una vista cacheada obliga a guardar
`TempData` al terminar, la respuesta fija una cookie y la política rechazaría guardarla.
La guarda del layout solo lee el aviso si la petición trae la cookie de mensajes (el patrón
del ejemplo `08-ProductosOptimizacion`).

Pruebas relacionadas: `ApiCatalogo_PublicaCabecerasDeCache`, `ApiCatalogo_AceptaCompresionGzip`,
`OutputCacheConfigTests` (la caché de salida real, con su conducto que cuenta llegadas),
`PrecioServiceTests` (dos peticiones, un cálculo) y `CacheConfigTests`.

## Decisiones tomadas

### Por qué la vista no pinta la entidad directamente

Las vistas de este proyecto no pintan nunca la entidad `Funko`: pintan un **ViewModel**
(`ListadoViewModel`, `FichaViewModel` o `AltaViewModel`) que la representa. Motivos:

1. **La entidad modela el negocio; la vista pinta una pantalla.** La entidad `Funko`
   vive en `FunkoApp.Shared/Models` y sus propiedades son las que pide el enunciado
   para el catálogo. Cada pantalla, en cambio, necesita lo suyo: el listado el
   recuento, la ficha el precio con IVA, el formulario sus opciones de categoría.
   Eso se calcula en el ViewModel, no en el `.cshtml`.
2. **Los datos de presentación no son propiedades del producto.** Como dice el ejemplo
   de clase (`02-ProductosMvc`, sección *El ViewModel expone solo lo que pide la vista*),
   un producto no *tiene* "sugerencias" ni "precio con IVA": esos datos son de
   presentación y viven en el ViewModel. El servicio no se entera y la entidad no crece.
3. **Desacoplamiento en los dos sentidos.** Si cambia la entidad (una propiedad nueva,
   otro origen de datos), se ajustan el servicio y los ViewModels y las vistas siguen
   pintando; y si cambia el diseño de una pantalla, no se toca la entidad.
4. **Tipado de verdad.** El modelo llega con `@model` y el compilador comprueba los
   nombres de propiedades antes de ejecutar nada. La alternativa (`ViewData`) guarda
   `object?` y falla en tiempo de ejecución: sirve para mensajes sueltos, no para el
   catálogo (apuntes del punto 08, §8.4.1).
5. **La vista pinta; no decide.** Las reglas (calcular el IVA, normalizar textos,
   convertir el formulario en entidad con `ToEntity()`) son comportamiento de los
   objetos ViewModel —la POO de la tarea 5— y no código suelto dentro del HTML.

## La tienda en páginas (tarea 6)

Cada pantalla de la visión Razor Pages es una página con su `@page`, su PageModel y
sus handlers `OnGet`/`OnPost`:

| Página | Ruta | PageModel | Handlers |
|---|---|---|---|
| Portada | `/` | `IndexModel` | `OnGetAsync` |
| Catálogo | `/Catalogo` | `CatalogoModel` | `OnGetAsync` |
| Categorías | `/Categorias` | `CategoriasModel` | `OnGetAsync` |
| Ficha | `/funkos/{id:int}` | `FichaModel` | `OnGetAsync` |
| Gestión | `/Admin/Funkos` | `FunkosModel` | `OnGetAsync`, `OnPostSaveAsync`, `OnPostDeleteAsync` |
| Acceso / Salida | `/Auth/Login`, `/Auth/Logout` | `LoginModel`, `LogoutModel` | `OnPostAsync`, `OnGetAsync` |

## Migración MVC → Razor Pages (tarea 6)

Se migró **una acción de MVC vista a vista**: `FunkosController.Detalle` (visión MVC)
se trasladó a la página `Pages/Funkos/Ficha` (visión Razor Pages), con el mismo HTML,
la misma lógica y las mismas respuestas.

| En la acción MVC | En la página Razor Pages |
|---|---|
| `Detalle(long id, ...)` | `OnGetAsync(long id, ...)` (el handler que busca el verbo GET) |
| `[HttpGet("funkos/{id:int}")]` | `@page "~/funkos/{id:int}"` |
| `return View(new FichaViewModel(funko))` | `return Page()` con `Funko` y `PrecioConIva` en el PageModel |
| `FichaViewModel.PrecioConIva` | `FichaModel.PrecioConIva` |
| `return NotFound()` si no existe | `return NotFound()` idéntico |

La diferencia de arquitectura es esa última fila de la tabla de equivalencias: en MVC
la vista pinta un **ViewModel** que le manda la acción; en Razor Pages el **PageModel**
expone las propiedades que la vista pinta. Los dos caminos llevan al mismo HTML.

**Comprobación de que responde igual** (las dos aplicaciones en marcha, misma URL
`/funkos/1`):

| Petición | Visión Razor Pages | Visión MVC |
|---|---|---|
| `GET /funkos/1` | 200, «Batman», 30,19 € | 200, «Batman», 30,19 € |
| `GET /funkos/99` | 404 | 404 |
| `GET /funkos/abc` | 404 | 404 |

### La colisión de rutas y cómo se resolvió

La página migrada tenía que responder **en la misma URL que la acción** (`/funkos/1`),
y ahí apareció el choque de las dos formas de declarar rutas:

- **La ruta de una página cuelga de su carpeta.** Con `@page "{id:int}"` en
  `Pages/Funkos/Ficha.cshtml`, la URL que responde es `/Funkos/Ficha/{id}`, no
  `/funkos/{id}`: la misma página con dos direcciones distintas según la visión, y
  la migración "no respondería igual".
- **Solución: anclar la plantilla con `~`.** `@page "~/funkos/{id:int}"` pone la ruta
  desde la raíz del sitio y la página responde exactamente en `/funkos/1`, como la
  acción `[HttpGet("funkos/{id:int}")]` del controlador. Es la misma equivalencia que
  traen los ejemplos de clase: `@page "~/producto/{id:int}"` ↔ `[Route("producto/{id:int}")]`.
- **Comprobación:** la dirección colgada de la carpeta (`/Funkos/Ficha/1`) ahora
  devuelve **404**: cada página tiene una sola ruta y no hay dos URLs para la misma
  pantalla. Y como la plantilla lleva `:int`, `/funkos/abc` tampoco encaja (**404**)
  y ninguna otra página (`/Catalogo`, `/Categorias`, `/Admin/Funkos`, `/Auth/*`)
  compite por `/funkos/{id}`.

## Validaciones y seguridad (tarea 8)

- **Validación en servidor con atributos y avisos en la vista.** Los datos del formulario
  se validan con DataAnnotations en `AltaViewModel` (`Required`, `StringLength`, `Range`)
  y la vista pinta sus avisos con `asp-validation-for` y `asp-validation-summary`. Los
  formularios enganchan además `_ValidationScriptsPartial` para el chequeo en el cliente,
  pero **el servidor vuelve a validar siempre**: con JavaScript desactivado, un envío con
  el nombre vacío responde **200** con el aviso «El nombre es obligatorio» y **no guarda
  nada** (comprobado con `curl`). El orden de la acción es el del ejemplo: primero el
  `ModelState`, después convertir el modelo y tocar el disco.
- **Token antifalsificación.** El Form Tag Helper emite el campo oculto
  `__RequestVerificationToken` junto a su cookie. En la visión MVC los POST lo exigen con
  `[ValidateAntiForgeryToken]`; en Razor Pages lo exige el propio framework en los handlers
  de POST. **Comprobado con `curl`**: un envío sin token responde **400** y no toca nada
  (en las dos visiones), y el mismo envío con token sigue funcionando.
- **Revisión de `Html.Raw`.** Ninguna vista de las dos visiones usa `Html.Raw`,
  `HtmlString` ni `IHtmlContent`: todos los datos del usuario se pintan escapados. Ya se
  comprobó en la tarea 2 con un `<script>` en el nombre de un funko, que sale como texto.
- **El aviso de acceso fallido no delata.** El acceso responde con un único mensaje —
  «Usuario o contraseña incorrectos.» — que no dice cuál de los dos datos falló: revelarlo
  ayudaría a adivinar correos válidos. La página de acceso actual es provisional (la
  sustituye Identity en la tarea 11) y el ejemplo mantiene exactamente esta misma regla
  de un solo mensaje.

## La foto del funko: ficheros (tarea 9)

- **Subida con `IFormFile`.** El campo `ImagenFile` del `AltaViewModel` viaja en un
  formulario `enctype="multipart/form-data"` (sin ese atributo el fichero llega vacío).
  El ViewModel solo transporta el fichero: **toda la decisión de guardarlo vive en
  `FunkoApp.Shared/Services/Storage/`** (`IStorageService`, `StorageService` y
  `StorageResult`, como el ejemplo).
- **Las comprobaciones, en orden:** extensión (lista blanca `Storage:AllowedExtensions`
  en `appsettings.json`), tamaño por fichero (`Storage:MaxFileSize`, 5 MB) y **firma**
  de los primeros bytes (`FF D8 FF` en JPEG, la firma de 8 bytes del PNG, `GIF87a`/`GIF89a`
  en GIF): renombrar un `.exe` a `.jpg` no basta. Si algo falla, el formulario vuelve
  con el motivo y no se guarda nada a medias.
- **El nombre lo decide el servidor:** `fecha_guid8_nombre-saneado.extensión`
  (por ejemplo `20261205211650_f8438a28_foto.png`), de modo que dos subidas con el mismo
  nombre no se pisan y un nombre con `../` no escribe fuera del almacén (`uploads/funkos/`
  dentro de `wwwroot`, que el propio servicio crea).
- **Descarga con `File`/`PhysicalFile`** y `Content-Disposition: attachment`, igual en las
  dos visiones (`GET /Funkos/Descargar?ruta=...`). La ruta pública se resuelve contra
  `wwwroot` con `GetPhysicalPath`, que devuelve `null` si la ruta **escapa del directorio**
  (`../../appsettings.json`, rutas absolutas): la respuesta es **404** y no se sirve nada.
  Comprobado en las dos visiones; el enlace de descarga sirve igual para una imagen subida
  que para la de por defecto.
- El techo `[RequestSizeLimit(10 MB)]` corta la petición antes de leerla entera. En la
  visión MVC va en la acción; en Razor Pages **va en la clase del PageModel, no en el
  handler** (el compilador lo exige con el error `MVC1001`, el mismo que documenta el
  ejemplo para los atributos de autorización).

## Estado: visitas, avisos y cesta (tarea 10)

- **Sesión.** `SessionConfig.AddSessionState` registra el almacén en memoria y la cookie
  de sesión (`HttpOnly`, `IsEssential`, 20 minutos de inactividad), con **un nombre por
  visión** (`.AspNetCore.Session.RazorPages` / `.AspNetCore.Session.Mvc`): las cookies
  ignoran el puerto y, sin nombres distintos, las dos apps se pisarían la sesión.
  `UseSession()` va después de `UseRouting()`, porque es quien entrega la cesta a cada página.
- **Contador de visitas en sesión.** La portada cuenta las visitas del visitante en la
  sesión (`ViewData["Visitas"]`): la primera visita crea el contador y desde ese momento
  **aparece la cookie de sesión** en F12 (*Application > Cookies*). Comprobado: `Visita nº 1`,
  `Visita nº 2`…
- **Aviso «funko añadido» con TempData.** Añadir, quitar y vaciar la cesta son POST con el
  patrón PRG: el POST devuelve **302** y el mensaje viaja en TempData, que sobrevive una
  petición y se borra al leerse. Comprobado que el aviso aparece en la siguiente petición
  y no después.
- **Cesta en sesión.** `ICartService`/`CartService` sobre la sesión, con las líneas como
  objetos completos guardados por JSON (`SessionExtensions.SetJson`/`GetJson`). Añadir el
  mismo funko sube la cantidad de su línea; el componente `resumen-carrito` del layout pide
  el resumen en cada petición y pinta el contador del menú.
- **Cookie de preferencias.** `ViewPreference` guarda el modo del catálogo (fichas o lista)
  en una cookie que escribe el servidor con **`HttpOnly` y `Expires`** (más `SameSite=Lax`
  y `Path=/`). Comprobado en las cabeceras:
  `Set-Cookie: preferencia_vista=lista; expires=...; path=/; samesite=lax; httponly`.
  Un valor manipulado cae en el modo por defecto.
- **Comprobación de la cookie de sesión manipulada:** al cambiar **un solo carácter** de la
  cookie, el servidor no puede descifrarla y **monta datos nuevos** (la cesta vuelve a estar
  vacía y el log muestra `Error unprotecting the session cookie`): cada visitante con su
  sesión, como debe ser.

## Dueños de la tienda con Identity (tarea 11)

- **Identity sobre el `AppDbContext`.** `AppUser : IdentityUser` y `AppDbContext :
  IdentityDbContext<AppUser>`: las tablas de usuarios y las del catálogo conviven en el
  mismo contexto (la llamada a `base.OnModelCreating` es la que crea el esquema de Identity).
  `AuthenticationConfig.AddIdentityCookies("RazorPages")` registra `AddIdentity` con sus
  **políticas** (clave de 8+ caracteres con mayúscula, dígito y símbolo; correo único) y
  configura la cookie de identidad con nombre por visión, `LoginPath = /Account/Login` y
  `AccessDeniedPath = /Account/AccessDenied`.
- **Alta y acceso con correo y clave.** `Pages/Account/`: `Registro` (alta, con la política
  de claves rechazando las flojas), `Login` (acceso con `PasswordSignInAsync` y **un solo
  mensaje** para correo y clave), `Salir` (`SignOutAsync`, que **borra la identidad**) y
  `AccessDenied` (la página de acceso denegado).
- **Zona de gestión con `[Authorize(Roles = "Admin")]`** sobre `/Admin/Funkos`, con el rol
  sembrado por `UserSeeder` (`admin@funkoverse.es` / `Clave1234!`). Comprobado: sin identidad
  redirige al acceso, el admin entra al panel, **un usuario sin rol recibe la página de
  acceso denegado** y el cierre de sesión devuelve el menú al estado anónimo.

## CRUD completo de funkos (ampliación)

- **La edición que faltaba en la visión MVC.** `FunkosController.Editar` (GET precarga y
  POST guarda) con la estructura del `ProductosController.Editar` del ejemplo
  `03-ProductosFormularios`: PRG con `TempData`, antiforgery, `[Authorize(Roles = "Admin")]`
  y la **«Alternativa A»** —el `Id` de la ruta y el del campo oculto tienen que coincidir—.
  En la visión Razor Pages el CRUD ya estaba en `/Admin/Funkos` (alta, `?editar=` y baja).
- **`[FromRoute]` en el `id` de la edición (UD02, 4.3.4.3).** Sin este atributo, el enlazado
  mira el formulario **antes** que la ruta: un campo `Id` manipulado con F12 alimentaba al
  parámetro `id` y la comprobación no servía de nada (comprobado: el POST tramposo llegó a
  editar otro registro). Con `[FromRoute]` el id solo puede venir de la ruta y la
  «Alternativa A» del ejemplo pasa a ser real.
- **El partial `_FormularioFunko`** compartido por `Alta.cshtml` y `Editar.cshtml`, como el
  `_FormularioProducto` del ejemplo: la única diferencia entre alta y edición está en el
  modelo y en el campo oculto `Id`. La precarga vive en `AltaViewModel.ToFormViewModel`,
  para que las dos visiones la hagan igual.
- **La imagen se conserva al editar.** El formulario lleva un campo oculto con la ruta
  actual (`Alta.Imagen` / `Imagen`): si no se sube otra, `ToEntity` conserva esa ruta
  (antes se perdía porque el formulario no la devolvía).
- **Nombre único también al editar.** Un test descubrió que `UpdateAsync` confiaba solo en
  la excepción del índice único, que **EF Core InMemory no hace cumplir**: dos funkos podían
  quedar con el mismo nombre y el aviso del formulario nunca saldría. Ahora `UpdateAsync`
  lleva la misma comprobación previa que `CreateAsync` (decisión confirmada).

## El carrito desde la tarjeta y las casillas a su tamaño (ampliación)

- **«Añadir al carrito» en `_TarjetaFunko`** (las dos visiones): el mismo formulario POST con
  su token que ya había en la ficha, para portada, catálogo y categorías. En la vista MVC en
  modo lista no se pone porque la fila entera ya es un enlace.
- **Las casillas ya no son enormes.** La regla `.admin-form input:not([type=file])` les
  aplicaba los 43px de alto de los campos de texto. Ahora se excluyen, tienen su tamaño
  normal (`16px`, con `accent-color`) y su etiqueta va en línea (`label.casilla`): las
  etiquetas del alta/edición y el «Mantener la sesión abierta» de los accesos.

## Pruebas: unitarias, de integración y E2E (ampliación)

Los tests son **del back** (código de servidor) y usan lo explicado en **UD02**
(`28-testing.md` y `10-pruebas-despliegue.md`): pirámide de tests, AAA, NUnit + FluentAssertions
+ Moq con `Verify`, y `WebApplicationFactory` para integración. Los E2E van con **Bruno**
(selección confirmada), siguiendo los apuntes de DAW 06 (`04-Automatizacion-APIs.md` 4.3 y
`05-Pruebas-E2E.md` 5.1: Bruno para flujos HTTP, no para interacción de DOM).

**Proyecto `FunkoApp.Test`** (naming del `ProductosWeb.Test` del ejemplo 03), con
`[Category("Unit")]` y `[Category("Integration")]`:

| Batería | Qué cubre | Cómo |
| --- | --- | --- |
| `Unit/Services/FunkoServiceTests` | CRUD del catálogo: alta, duplicados, edición (sin tocar la baja lógica), nombre repetido, baja lógica y casos inexistentes | `AppDbContext` real sobre **EF Core InMemory** (decisión confirmada: el servicio no tiene repositorio que mockear, y así lo hace el `ProductosWeb.Test` del ejemplo) |
| `Unit/Services/CartServiceTests` | La cesta: añadir, repetido, quitar, vaciar, resumen y el aviso de «sin petición detrás» | `SesionFake` + `AccessorFake` (dobles escritos en el proyecto de tests, como el «IValueProvider de prueba» del ejemplo) |
| `Unit/ViewModels` y `Unit/Mappers` | `ToEntity`/`ToFormViewModel` y `FunkoMapper` | Objetos reales, sin mocks (clases puras) |
| `Unit/Binders` | El binder de decimales (coma, punto, vacío, no numérico) y su proveedor | `ProveedorDeValoresFake` + contextos simulados con **Moq** y su `Verify` |
| `Unit/Controllers/FunkosControllerTests` | Las decisiones del controlador MVC, sobre todo la edición | **Moq** sobre `IFunkoService`/`IStorageService` con `Verify`: el `Id` manipulado no debe llamar a `UpdateAsync` (`Times.Never`) |
| `Integration/RazorPagesTests` y `Integration/MvcTests` | La app entera por HTTP: portada/catálogo/fichas 200 y 404, gestión protegida, **ciclo CRUD con el admin**, carrito y el `Id` manipulado | `WebApplicationFactory` (28.10) con la base InMemory **por fábrica** (el ejemplo cambia el `DbContextOptions`; el nombre se decide una vez, no por scope) |

**Colección E2E `Bruno/`** (41 peticiones, 63 aserciones): `01-catalogo` (lecturas y el 404),
`02-identidad` (sin identidad, acceso del admin, alta de un usuario sin rol y acceso
denegado), `03-crud` (alta, formulario inválido, edición, baja y salida del catálogo),
`04-carrito` (añadir desde la tarjeta, quitar y vaciar) y `05-mvc` (el mismo ciclo en MVC y
el **intento con el `Id` manipulado**). Cada caso prepara sus datos con nombres únicos, así
que la colección se puede repetir.

```
dotnet test FunkoApp/FunkoApp.Test/FunkoApp.Test.csproj   # 140 tests: unitarias + integración
cd Bruno && bru run --env local                          # 41 peticiones E2E (los dos servidores arriba)
```

Ojo con el formato: la CLI de Bruno instalada (4.3.0) usa la gramática v2 (`get { url: ... }`,
`script:pre-request`, `settings { followRedirects: false }`). Ese último ajuste es el que
permite comprobar los **302** del patrón PRG: por defecto Bruno sigue las redirecciones y
`res.getStatus()` devuelve el 200 final.

## Repaso de clase: identidad, compra, catálogo, Mi zona y contador de vistas

Los cinco puntos remarcados en clase, en las dos visiones y dentro del mismo margen
(UD03 hasta el apartado 19):

- **1. Autenticación y autorización de usuario y Admin.** Dos niveles: `[Authorize]`
  (cualquier cuenta identificada, que es quien puede comprar) y
  `[Authorize(Roles = UserSeeder.RolAdmin)]` (la gestión del catálogo). El servidor
  vuelve a comprobarlo en cada acción aunque alguien escriba la URL a mano.
- **2. Comprar funkos.** El botón «Añadir al carrito» lo ve todo el mundo (tarjetas y
  ficha), pero sin identidad la petición **redirige al acceso**: en MVC con
  `[Authorize]` en la acción `Anadir` (19.3.3) y en Razor Pages con la comprobación en
  el handler, porque allí el `[Authorize]` se aplica a la página entera y la cesta se
  puede seguir mirando sin identificarse.
- **3. Catálogo con los botones solo para el Admin.** En el catálogo público aparecen
  «Nuevo (Añadir un Funko)», «Actualizar» y «Borrar» solo con `User.IsInRole("Admin")`
  (19.8.10). La vista solo decide qué se pinta: la regla de verdad está en el servidor.
- **4. Crear cuenta, Acceso, Cerrar sesión y Mi zona.** Los cuatro botones en el menú.
  `Pages/Account/MiCuenta` y `Views/Cuenta/MiCuenta` (el `MiCuenta` de la gestión de
  cuentas) enseñan el perfil —el correo viene de la claim de la cookie de identidad— y
  el rol, y cambian la contraseña con `UserManager.ChangePasswordAsync`, que vuelve a
  aplicar la política de claves. Tras el cambio se refresca la identidad con
  `SignInManager.RefreshSignInAsync`.
- **5. Contador de vistas por funko.** El contador es un dato **de todos** (punto 17.5.1:
  «el recuento de reproducciones de un vídeo es de todos»), así que vive en el servicio
  `ContadorVistas` registrado como `AddSingleton` (el `ContadorAltas` del reto 17.9).
  La ficha de cada funko —su plantilla— suma una vista al mostrarse y enseña el total.

Comprobado en las dos visiones: el anónimo no ve los botones de gestión y su compra
accede en el **302** del login; el admin ve los tres botones y entra en Mi zona; la
ficha pasa de «1 vistas» a «2 vistas»; el cambio de contraseña rechaza las claves que
no coinciden y la clave vieja deja de servir. La batería: **140/140 tests** (unitarias
y de integración) y **41 peticiones E2E / 63 aserciones** con Bruno.


## Seguridad: cabeceras, límite de peticiones y salida (auditoría)

Tras la auditoría (`AUDITORIA-SEGURIDAD.md`, en la raíz) se aplicaron las medidas que el
temario respalda (puntos 15.6, 15.7, 15.4 y 18.5):

- **Cabeceras de seguridad** (`SecurityHeadersMiddleware`, punto 15.6): `nosniff`,
  `X-Frame-Options: DENY`, `Content-Security-Policy: default-src 'self'` y
  `Referrer-Policy`, en toda respuesta. El script del `_Layout` vive en
  `wwwroot/js/app-dialog.js` (los scripts en línea los bloquea la CSP) y sus textos
  localizados viajan en `data-*` del diálogo.
- **Límite de peticiones por niveles** (`RateLimitMiddleware`, punto 15.7): general
  (5 cada 10 s), escrituras (20 por minuto) y acceso (10 por minuto), con **429** y
  `Retry-After`. Los cupos viven en la sección `RateLimit`: estrictos en producción y
  relajados en Development para poder trabajar y ejecutar las suites.
- **Cierre de sesión con POST y token** (punto 15.4): un GET ya no desconecta. Al salir,
  además de `SignOutAsync`, se vacía la sesión (`HttpContext.Session.Clear()`), para que
  la cesta no sobreviva al cierre (punto 18.5).
- **Token antifalsificación en todos los POST de MVC**, también en `Login` y `Registro`.
- **Contenedores sin root** (punto 25.5): `USER appuser` (uid 10001), `curl` solo para el
  `HEALTHCHECK` de `/health`, en los dos `Dockerfile` por fases.

Los tests de los middlewares (5 nuevos) van en `FunkoApp.Test/Unit/Middlewares/`. Quedan
pendientes de confirmación del profesor el bloqueo de accesos de Identity (`lockoutOnFailure`)
y la marca `Secure` de las cookies: su detalle no aparece en los materiales consultados.

## Localización (siguiendo el ejemplo 09-ProductosLocalizacion)

Las dos visiones registran la configuración compartida `AddAppLocalization()` y activan `UseAppLocalization()` antes del enrutamiento. Cada proyecto web contiene su propia clase `SharedResource` y sus recursos `SharedResource.resx`, `SharedResource.en-US.resx` y `SharedResource.ja-JP.resx` en la raíz, junto al marcador. El selector `/Idioma?lang=...` valida la cultura y guarda la cookie estándar `.AspNetCore.Culture`. Se localizan la navegación, la portada/índice y el acceso.


## Conversión manual de divisas

Los importes del catálogo, la cesta y la base de datos se conservan siempre en euros.
La capa de presentación utiliza `FunkoApp.Shared.Services.Localization.CurrencyConverter`
para convertir únicamente el importe mostrado según la cultura activa:

- `es-ES`: EUR, sin conversión.
- `en-US`: USD, con el tipo manual `1 EUR = 1.08 USD`.
- `ja-JP`: JPY, con el tipo manual `1 EUR = 160 JPY` (redondeo a yen entero).

Los tipos son valores orientativos de demostración, no cotizaciones en tiempo real.
Para actualizarlos basta con modificar `EuroToUsDollar` y `EuroToYen` en
`FunkoApp.Shared/Services/Localization/CurrencyConverter.cs`. La conversión solo
afecta a lo que se presenta en pantalla: no cambia los precios guardados ni los
importes internos utilizados por el carrito y las operaciones de negocio.

## Configuración por entornos (tarea 12, punto 20)

La tienda se configura por fuera, con el patrón de opciones del ejemplo
`07-ProductosConfiguracion`:

- **Una sección, una clase, un objeto.** La sección `Tienda` (`Nombre`, `Moneda`, `Iva`)
  se liga a `Config/TiendaConfig.cs` en `OptionsConfig.AddAppOptions` y llega a las
  vistas como `IOptions<TiendaConfig>`: la portada pinta nombre, moneda e IVA en las dos
  visiones (propiedades del `PageModel` en Razor Pages, `ViewData` en MVC).
- **`ValidateOnStart`.** La aplicación no arranca si `Tienda:Nombre` viene vacía: la
  validación se ejecuta al arrancar, no a mitad de una petición (test
  `SeccionTienda_SinNombre_LanzaOptionsValidationException`).
- **Superposición clave a clave.** `appsettings.json` trae los valores base;
  `appsettings.Development.json` redefine solo el nombre (`FunkoVerse DEV`) y
  `appsettings.Production.json` solo su `Logging`. En Development gana el del entorno y
  las demás claves siguen del base (test `SeccionTienda_SoloRedefineElNombre_...`).
- **Secretos fuera del repositorio.** Los dos proyectos web llevan su `UserSecretsId`:
  `dotnet user-secrets set "Tienda:Iva" "21" --project FunkoApp/FunkoApp.RazorPages` gana
  al fichero solo en Development. En producción, la variable de entorno
  `Tienda__Nombre=Funko-ENV` gana a los tres ficheros, sin tocar código.
- **`Program.cs` como índice.** El cableado vive en `FunkoApp.Shared/Infrastructures/`
  (`AddAppOptions`, `AddDatabase`, `AddServices`, `AddCaching`, `AddOutputCacheConfig`,
  `AddSessionState`, `AddIdentityCookies`, `AddAppLocalization`): el arranque de cada
  visión solo encadena llamadas.

Se borró de los `appsettings` el bloque `Api` que quedaba del antiguo front sobre API y
que ningún código leía.

## Registro con ILogger (tarea 15, punto 23)

Las operaciones del catálogo dejan su trazo en `FunkoService`, con los tres niveles que
pide la tarea: **information** al listar (`Listando el catálogo completo: {Total} funkos`),
**warning** sin stock (la compra que se rechaza por stock insuficiente) y **error con
excepción** cuando el guardado falla (`LogError(ex, ...)` con la pila del `DbUpdateException`).
El resto de operaciones siguen con su nivel (debug al leer, warning en los nombres
repetidos).

Las páginas de error ya son distintas según el entorno, como el ejemplo: en Development
manda la página de desarrollador con la traza; en el resto, `UseExceptionHandler` lleva a
`/Error` (Razor Pages) o `/Funkos/Error` (MVC) con el `ErrorViewModel`.

## Pruebas de página con Playwright (tarea 15, punto 24)

El proyecto **`FunkoApp.Test.E2E`** abre Chromium contra las aplicaciones en su puerto
(5044 Razor Pages, 5045 MVC) y comprueba, en cada visión: la portada, el **flujo de alta**
(entrada del Admin, formulario, PRG y el funko nuevo en el listado) y la respuesta **404**
a una ruta inexistente. Sigue el ejemplo `10-ProductosTesting`: sin referencias a los
proyectos de la solución, `PageTest` de `Microsoft.Playwright.NUnit` y localizadores por
rol e identificador (los `data-testid` del ejemplo se sustituyen por los `id` que generan
los Tag Helpers y por `GetByRole`).

Para ejecutarlas se levantan las dos aplicaciones y después se lanzan las pruebas:

```bash
# Una sola vez: instalar el navegador del paquete instalado
pwsh FunkoApp/FunkoApp.Test.E2E/bin/Debug/net10.0/playwright.ps1 install chromium

dotnet run --project FunkoApp/FunkoApp.RazorPages   # terminal 1 (5044)
dotnet run --project FunkoApp/FunkoApp.Mvc          # terminal 2 (5045)
dotnet test FunkoApp/FunkoApp.Test.E2E              # terminal 3
```

Van en un proyecto aparte a propósito: así `dotnet test FunkoApp.Test` (unitarias e
integración) sigue en verde sin necesitar servidor ni navegador.

## Despliegue (tarea 16, punto 25)

- **Publicación.** `dotnet publish FunkoApp/FunkoApp.RazorPages -c Release -o publish`
  deja la carpeta lista; se ejecuta con `dotnet FunkoApp.RazorPages.dll` y responde con el
  entorno que el servidor declare (por defecto, `Production`).
- **Dockerfile por fases**, uno por visión, en la raíz de su proyecto
  (`FunkoApp.RazorPages/Dockerfile` y `FunkoApp.Mvc/Dockerfile`): la etapa `build` copia
  primero los `.csproj` (el compartido y el de la visión), restaura, publica; la etapa
  `ejecucion` se queda solo con `publish` sobre `aspnet:10.0`, escucha en el **8080** y
  arranca el ensamblado de su visión. El `.dockerignore` vive junto a la solución, que es
  el contexto de construcción.
- **Construir y ejecutar** (desde la carpeta `FunkoApp/`):

  ```bash
  docker build -f FunkoApp.RazorPages/Dockerfile -t funkoverse-pages:1.0 .
  docker run -d --name funkoverse -p 8080:8080 -e "Tienda__Nombre=FunkoVerse Docker" funkoverse-pages:1.0
  curl http://localhost:8080/            # la portada con el nombre de la variable
  curl http://localhost:8080/health      # {"status":"healthy",...}
  ```

  La configuración llega por fuera con `-e` o `--env-file`; lo que no puede morir con el
  contenedor (las subidas) se monta con `-v /srv/uploads:/app/wwwroot/uploads`.
- **Sondeo de salud:** `GET /health` responde `200` con `{"status":"healthy",...}`, la ruta
  ligera que usan Render y los orquestadores para saber si el contenedor sigue vivo.
- **GitHub Actions:** `.github/workflows/despliegue.yml` encadena dos trabajos con
  `needs`: `pruebas` (restore, build y `dotnet test` del back) y `publicar` (construye y
  sube las dos imágenes). Las pruebas mandan: si fallan, no se publica nada. Las
  credenciales del registro van en los secretos del repositorio, no en el YAML.
- **Render:** se conecta el repositorio, el servicio detecta el Dockerfile y construye la
  imagen, las variables se pegan en su panel y cada empujón a `main` vuelve a desplegar.

En este proyecto no se usa `HEALTHCHECK` en el Dockerfile: la imagen `aspnet` no trae
`curl` ni `wget` y la comprobación HTTP la hace la plataforma contra `/health`.
