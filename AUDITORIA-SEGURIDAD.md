# Auditoría de seguridad — FunkoVerse (Práctica 3)

- **Aplicación:** FunkoVerse — dos visiones (`FunkoApp.RazorPages` y `FunkoApp.Mvc`) sobre `FunkoApp.Shared`.
- **Fecha:** diciembre de 2026.
- **Alcance:** los puntos de **seguridad explicados en el temario de UD03** — mapa de ataques y defensas (15.2), XSS (15.3), CSRF (15.4), campos ocultos e identificadores (15.5), cabeceras de seguridad (15.6), límite de peticiones (15.7), errores, tamaños y ficheros (15.8), atributos de cookie y sesión (18.1.3 y 18.5), Identity (19), secretos (20.6), caché (21.6), pruebas (24.6) y despliegue (25.5).
- **Método:** revisión estática del código y de la configuración, contrastada con la batería de pruebas del proyecto (140 tests) y la colección Bruno (41 peticiones). Las comprobaciones manuales que faltan se indican al final.

---

## 1. Resumen

| ID | Severidad | Hallazgo | Dónde | Temario |
|----|-----------|----------|-------|---------|
| F-01 | 🔴 Alta | Faltan las cabeceras de seguridad (clickjacking, CSP…) | Las dos apps | 15.6 |
| F-02 | 🔴 Alta | Sin límite de peticiones: fuerza bruta sobre el acceso | Las dos apps | 15.7 |
| F-03 | 🟠 Media | El acceso no bloquea tras intentos fallidos (`lockoutOnFailure: false`) | Login de las dos visiones | 15.2, 15.7 |
| F-04 | 🟠 Media | Dos POST de MVC sin token antifalsificación | `CuentaController` | 15.4 |
| F-05 | 🟠 Media | Cookies de sesión e identidad sin `Secure` | `SessionConfig`, `AuthenticationConfig` | 18.1.3, 18.5 |
| F-06 | 🟠 Media | Cerrar sesión no vacía la sesión: la cesta sobrevive al logout | `Salir` / `Cuenta.Salir` | 18.5 |
| F-10 | 🟠 Media | El cierre de sesión es un **GET sin token**: cualquiera puede desconectarte con un enlace | `Salir` de las dos visiones | 15.4 |
| F-07 | 🟡 Baja | La visión MVC no redirige a HTTPS (HSTS sin redirección) | `Program.cs` de MVC | 15.6, 25.5 |
| F-08 | 🟡 Baja | El contenedor Docker corre como root | Los dos `Dockerfile` | 25.5 |
| F-09 | 🟡 Baja | Credenciales de laboratorio escritas en el repositorio | `UserSeeder`, README, tests E2E | 20.6, 24.6 |

---

## 2. Defensas que ya están bien (comprobadas en el código)

| Amenaza (temario) | Estado | Evidencia |
|---|---|---|
| **XSS** (15.3) | ✅ | Ninguna vista usa `Html.Raw`, `HtmlString` ni `IHtmlContent`: todo lo que se pinta se escapa. Comprobado por búsqueda en las 2 visiones y por los tests de escapado de la tarea 2. |
| **CSRF** (15.4) | ✅ parcial | Los 6 POST de `CarritoController` y los 3 de `FunkosController` llevan `[ValidateAntiForgeryToken]`; en Razor Pages lo exige el framework en todos los POST. **Salvo F-04.** |
| **Campos ocultos / Id manipulado** (15.5) | ✅ | `Editar` recibe el `id` con `[FromRoute]` y compara con el del formulario antes de tocar nada; cubierto por `Editar_ConIdDeFormularioDistinto_NoActualizaNada` y por Bruno `05-mvc/09-editar-id-manipulado`. |
| **Validación en servidor** (15.1) | ✅ | `DataAnnotations` en `AltaViewModel` y comprobación de `ModelState` antes de convertir y guardar; sin JavaScript el envío inválido se rechaza igual. |
| **Denegación por tamaño** (15.8) | ✅ | `[RequestSizeLimit(10 MB)]` en las acciones y PageModels de subida. |
| **Filtración de errores** (15.8) | ✅ | `UseExceptionHandler` en producción con página limpia (`/Error` y `/Funkos/Error`); los detalles van al registro (`ILogger`). |
| **Path traversal y subida** (15.8, 16) | ✅ | `StorageService`: lista blanca de extensiones, techo de tamaño, **firma de los primeros bytes**, nombre generado por el servidor y `GetPhysicalPath`/`GetPhysicalPath` con comprobación de que la ruta no escapa de `wwwroot`. Cubierto por 26 tests y por Bruno. |
| **Credenciales en la respuesta de acceso** (15.2) | ✅ | Un único mensaje («Usuario o contraseña incorrectos»): no delata cuál de los dos datos falla. |
| **Datos de la cuenta** (18.3) | ✅ | La cesta vive en **sesión** (servidor); solo viaja el identificador opaco en la cookie. |
| **`HttpOnly`** (18.1.3) | ✅ | Sesión, identidad y cookie de preferencias se escriben con `HttpOnly` desde el servidor. |
| **`SameSite`** (18.5) | ✅ | `Lax` (explícito en la cookie de preferencias, por defecto en las otras). |
| **Política de claves y roles** (19) | ✅ | 8+ caracteres con mayúscula, minúscula, dígito y símbolo; correo único; gestión con `[Authorize(Roles = "Admin")]` comprobada en servidor. |
| **Secretos fuera del repositorio** (20.6) | ✅ | No hay secretos en `appsettings`; los proyectos web tienen `UserSecretsId` y la configuración sensible entra por variables de entorno (`Tienda__...`). `appsettings.Production.json` solo trae su `Logging`. |
| **Caché compartida** (21.6) | ✅ | La caché de salida solo cubre lecturas públicas, **varía por `Cookie`** (cada navegador su entrada), se invalida al escribir y el `TempData` del layout va con la guarda que evita guardar respuestas con `Set-Cookie`. Datos del usuario nunca en caché compartida. |
| **Pruebas** (24.6) | ✅ | Solo contra local (puertos 5044/5045 y fábricas en memoria), datos sintéticos con nombres únicos y ninguna prueba apunta a producción. |
| **Despliegue** (25.5) | ✅ parcial | Imagen mínima de ejecución (`aspnet:10.0` sin SDK ni fuentes), `.dockerignore`, etiquetas de versión (`:1.0`) y credenciales del flujo en los secretos de GitHub, nunca en el YAML. **Salvo F-08.** |

---

## 3. Hallazgos y medidas a tomar

### F-01 🔴 Faltan las cabeceras de seguridad
**Qué pasa:** ninguna respuesta lleva `X-Content-Type-Options`, `X-Frame-Options`, `Content-Security-Policy`, `Referrer-Policy` ni `Permissions-Policy`. Búsqueda comprobada en todo el código: no existe un middleware de cabeceras. Sin ellas, la web puede montarse en un iframe ajeno (clickjacking) y el navegador no tiene la segunda línea anti-XSS que describe el punto 15.6.

**Medida (15.6):** crear `Middlewares/SecurityHeadersMiddleware` con las cuatro cabeceras del apunte y registrarlo con `app.UseMiddleware<SecurityHeadersMiddleware>()` **antes de los endpoints** (para que las lleven también las respuestas de error) en las dos visiones:

```csharp
context.Response.Headers["X-Content-Type-Options"] = "nosniff";
context.Response.Headers["X-Frame-Options"] = "DENY";
context.Response.Headers["Content-Security-Policy"] = "default-src 'self'";
context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
```

**Ojo con CSP:** los dos `_Layout.cshtml` llevan un `<script>` en línea (el diálogo de confirmación). Con `default-src 'self'` ese script se bloquea: o se pasa a un fichero `.js` de `wwwroot/js` (la opción limpia) o se añade `'unsafe-inline'` a `script-src`, sabiendo que ahí se afloja la defensa.

**Cómo comprobarlo:** `curl -i http://localhost:5044/ | findstr /i "x-frame-options content-security"` en las dos apps.

---

### F-02 🔴 Sin límite de peticiones
**Qué pasa:** no hay rate limiting (ni middleware propio ni `AddRateLimiter`). Cualquiera puede martillear el servidor o probar contraseñas contra `/Account/Login` sin freno, que es exactamente la amenaza «Fuerza bruta / abuso» del mapa del punto 15.2.

**Medida (15.7):** registrar el limitador nativo con reglas por niveles, como indica el apunte:

| Nivel | Regla propuesta | Dónde |
|-------|-----------------|-------|
| General | 100 peticiones cada 15 s | Toda la app |
| Escritura | 20 POST por minuto | Formularios de gestión y carrito |
| Acceso | 10 intentos por minuto | `/Account/Login` |

La respuesta al superar el cupo es **429** con `Retry-After`. El orden en el conducto es antes de los endpoints.

**Cómo comprobarlo:** seis peticiones seguidas al acceso devuelven `200, 200, 200, 200, 429, 429` con `Retry-After` en las últimas.

---

### F-03 🟠 El acceso no bloquea tras intentos fallidos
**Qué pasa:** las dos visiones llaman a `PasswordSignInAsync(..., lockoutOnFailure: false)` (`Pages/Account/Login.cshtml.cs` y `CuentaController.Login`). Con `false`, Identity nunca bloquea la cuenta: un atacante puede probar claves sin límite ni retardo. El punto 15 abre justo con este ejemplo («cuando intentas entrar en tu banca con la contraseña equivocada tres veces, la web te bloquea… y ese bloqueo lo puso el servidor»).

**Medida (15.2, 15.7 y 19):** pasar `lockoutOnFailure: true` y configurar el bloqueo en `AuthenticationConfig`:

```csharp
options.Lockout.MaxFailedAccessAttempts = 5;
options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
```

**Cómo comprobarlo:** cinco accesos fallidos y el sexto responde con el bloqueo; el usuario válido queda fuera el tiempo configurado.

---

### F-04 🟠 Dos POST de MVC sin token antifalsificación
**Qué pasa:** en `CuentaController` solo `CambiarClave` (líneas 126-129) lleva `[ValidateAntiForgeryToken]`; los POST de **`Login` (línea 34)** y **`Registro` (línea 64)** no lo tienen. El punto 15.4 es tajante: «en MVC hay que declararlo con `[ValidateAntiForgeryToken]` en cada acción de escritura». Sin él, otra web puede enviar esos formularios con la sesión del navegador de la víctima (CSRF de acceso: identificar a la víctima con una cuenta del atacante).

**Medida:** añadir `[ValidateAntiForgeryToken]` a las acciones `Login` (POST) y `Registro` (POST) de `CuentaController`. (En Razor Pages no hace falta: el framework lo exige en todos los POST.)

**Cómo comprobarlo:** un `curl` con el formulario de acceso sin `__RequestVerificationToken` debe responder **400** en las dos visiones (ya existe esa prueba para los formularios del catálogo).

---

### F-05 🟠 Cookies de sesión e identidad sin `Secure`
**Qué pasa:** `SessionConfig.AddSessionState` fija `HttpOnly` e `IsEssential` pero no pide `Secure`, y `AuthenticationConfig` tampoco lo fija en la cookie de identidad. El apunte 18.2.2 lo advierte: la cookie de sesión «**no lleva `secure` por defecto, ni siquiera cuando la petición llega por HTTPS, así que esa marca hay que pedirla en la configuración**». Por HTTP real, la cookie viaja en claro y un proxy puede copiarla.

**Medida (18.5):** en las dos configuraciones de cookie:

```csharp
options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;  // Always en producción real
options.Cookie.SameSite = SameSiteMode.Lax;                      // explícito, como la de preferencias
```

**Cómo comprobarlo:** en F12 (Application > Cookies) o con `curl -i`, `Set-Cookie` debe salir con `secure` cuando la petición es por HTTPS.

---

### F-06 🟠 Cerrar sesión no vacía la sesión del visitante
**Qué pasa:** `Pages/Account/Salir` y `CuentaController.Salir` hacen `SignOutAsync()` (borra la cookie de identidad) pero **no vacían la sesión**: la cesta y el contador de visitas sobreviven al cierre de sesión. En un equipo compartido, quien entra después hereda la cesta del usuario anterior. El punto 18.5 lo pone como regla: «borra el recuerdo al cerrar sesión: `Response.Cookies.Delete` para las cookies del usuario y `HttpContext.Session.Clear()` para los datos de la sesión».

**Medida:** en los dos handlers de salida, además de `SignOutAsync()`:

```csharp
HttpContext.Session.Clear();   // la cesta y el contador del visitante, fuera
```

Y decidir qué hacer con la cookie de preferencias (`preferencia_vista`): si debe seguir, se documenta; si no, `Response.Cookies.Delete(ViewPreference.CookieName)`.

**Cómo comprobarlo:** añadir a la cesta, cerrar sesión y volver a entrar: la cesta debe estar vacía.

---

### F-10 🟠 El cierre de sesión es un GET sin token
**Qué pasa (hallazgo nuevo, aparecido al investigar la solución):** `Pages/Account/Salir` (handler `OnGet`) y `CuentaController.Salir` (`[HttpGet]`) cierran la sesión con una simple petición GET. Cualquier web ajena puede desconectar al visitante con un `<img src=".../Account/Salir">`; es la misma familia de la que habla el ejemplo `03-ProductosFormularios`: «el borrado también es POST con token: un enlace `<a href>` dispara un GET, y **un GET no debe borrar nada**».

**Medida (15.4 y ejemplo 06-ProductosIdentity):** pasar la salida a **POST con token** — `[HttpPost("/Account/Salir")] [ValidateAntiForgeryToken]` en MVC y `OnPostAsync` en la página de Razor Pages — y convertir el enlace del menú en un pequeño formulario con su token, como el resto de escrituras.

**Cómo comprobarlo:** un GET a `/Account/Salir` deja de desconectar; el botón del menú sigue cerrando la sesión.

---

### F-07 🟡 La visión MVC no redirige a HTTPS
**Qué pasa:** el `Program.cs` de `FunkoApp.RazorPages` llama a `app.UseHttpsRedirection()`, pero el de `FunkoApp.Mvc` solo tiene `UseHsts()`. HSTS sin redirección solo sirve a los navegadores que ya han entrado por HTTPS: la primera petición por HTTP sigue llegando en claro.

**Medida:** añadir `app.UseHttpsRedirection();` en `FunkoApp.Mvc/Program.cs` en el mismo sitio que en la otra visión (y mantener `UseHsts` solo fuera de Development).

---

### F-08 🟡 El contenedor Docker corre como root
**Qué pasa:** los dos `Dockerfile` no declaran usuario, así que el proceso corre como root dentro del contenedor, lo que el punto 25.5 desaconseja expresamente («usuario no root: el contenedor corre con un usuario de sistema»).

**Medida:** en la etapa de ejecución, la receta exacta del ejemplo `11-ProductosWeb`:

```dockerfile
RUN useradd --create-home --uid 10001 appuser \
    && chown -R appuser:appuser /app
USER appuser
```

El `chown -R appuser:appuser /app` es el que resuelve la escritura de `wwwroot/uploads` con
usuario sin privilegios. Y el mismo ejemplo **sí** monta el `HEALTHCHECK` que antes daba
por imposible: instala `curl` en la etapa de ejecución y comprueba `/health`:

```dockerfile
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1
```

**Cómo comprobarlo:** `docker ps` muestra el contenedor como `(healthy)` y `id` dentro del
contenedor responde `uid=10001(appuser)`.

---

### F-09 🟡 Credenciales de laboratorio escritas en el repositorio
**Qué pasa:** `UserSeeder` crea el admin con clave literal y esa clave aparece además en el README y en las pruebas Playwright. El esquema de semilla es el del ejemplo de clase (un admin de desarrollo), y la clave es sintética, pero el punto 20.6 manda que ningún secreto viva en el repositorio.

**Medida:** dejarlo como está mientras sea una práctica (documentado como **solo Development**), y si la semilla llegara a un entorno real, leer la clave de user secrets o de una variable de entorno (`Seed__AdminPassword`) y cambiarla en el primer acceso. En producción, la siembra de usuarios no debe ejecutarse (hoy ya es así: solo corre en Development).

---

## 4. Orden de actuación sugerido

1. **F-04** (5 minutos): dos atributos; cierra una puerta real.
2. **F-03** (5 minutos): `lockoutOnFailure: true` + política de bloqueo.
3. **F-06** (5 minutos): `Session.Clear()` al salir.
4. **F-05** (10 minutos): `SecurePolicy` en las dos cookies.
5. **F-01** (30 minutos): middleware de cabeceras + mover el JS en línea del layout a un `.js`.
6. **F-02** (30 minutos): limitador de peticiones por niveles.
7. **F-07** (1 minuto), **F-08** y **F-09** cuando se toque Docker y la documentación.

Con los pasos 1-6 quedan cubiertas todas las amenazas del mapa del punto 15.2 y las reglas de los puntos 18.5, 20.6 y 21.6.

---

## 5. Comprobaciones manuales pendientes

```bash
# Cabeceras (F-01): tras implementar el middleware
curl -i http://localhost:5044/ | findstr /i "x-frame-options x-content-type-options content-security-policy"

# Límite de peticiones (F-02): seis accesos seguidos
for /l %i in (1,1,6) do curl -i -s -o NUL -w "%%{http_code}\n" http://localhost:5044/Account/Login

# CSRF (F-04): POST de acceso sin token
curl -i -X POST -d "email=a@b.es&password=x" http://localhost:5045/Account/Login

# Cookies (F-05): mirar Set-Cookie en la respuesta de la portada
curl -i http://localhost:5045/ | findstr /i "set-cookie"

# Sesión al salir (F-06): manual en el navegador (cesta + logout + login)
```

---

## 6. Referencias del temario (UD03)

- `15-validaciones-seguridad.md` — 15.2 mapa de ataques, 15.3 XSS, 15.4 CSRF, 15.5 identificadores, 15.6 cabeceras, 15.7 límite de peticiones, 15.8 errores/tamaños/ficheros.
- `18-cookies-sesiones-cliente.md` — 18.1.3 atributos de cookie, 18.5 reglas de seguridad.
- `19-autenticacion-identity.md` — políticas de clave y autorización.
- `20-configuracion-entornos.md` — 20.6 secretos y entornos sin fugas.
- `21-optimizacion-rendimiento.md` — 21.6 reglas de seguridad de la caché.
- `24-testing-documentacion.md` — 24.6 reglas de seguridad de las pruebas.
- `25-docker-despliegue.md` — 25.5 reglas de seguridad del despliegue.

---

## 7. Investigación: cómo resuelve el temario cada hallazgo

Todo lo siguiente sale de los materiales de clase (apuntes de UD03 y ejemplos de `soluciones/`).
Donde el temario no llega, lo dice expresamente.

| Hallazgo | Material que lo resuelve | ¿Solución completa en el temario? |
|---|---|---|
| F-01 Cabeceras | `15-validaciones-seguridad.md` §15.6 | ✅ Sí: middleware entero en el apunte |
| F-02 Límite de peticiones | `15-validaciones-seguridad.md` §15.7 | ✅ Sí (middleware propio con código) / ⚠️ parcial si se quiere el limitador nativo |
| F-03 Bloqueo de accesos | §15.7 + ejemplo `06-ProductosIdentity` | ⚠️ Parcial: los umbrales no aparecen |
| F-04 Antiforgery en MVC | §15.4 + `06-ProductosIdentity` (`CuentaController`) | ✅ Sí: atributos exactos en el ejemplo |
| F-05 Cookie `Secure` | `18-cookies-sesiones-cliente.md` §18.1.3 y §18.5 | ⚠️ Parcial: la regla sí, la propiedad concreta no |
| F-06 Vaciar la sesión al salir | §18.5 + `06-ProductosIdentity` (`Salir`) | ✅ Sí: una línea del ejemplo |
| F-07 HTTPS en MVC | `20-configuracion-entornos.md` §20.1.3 | ✅ Sí: el bloque de código |
| F-08 Contenedor no root | §25.5 + `11-ProductosWeb` (Dockerfile) | ✅ Sí: receta completa, healthcheck incluido |
| F-09 Credenciales sembradas | §20.6 vs `06-ProductosIdentity` (`UserSeeder`) | ✅ El ejemplo hace exactamente lo mismo |
| F-10 Salida por GET | §15.4 + `03-ProductosFormularios` + `06-ProductosIdentity` | ✅ Sí: el ejemplo cierra con POST |

### F-01 — El apunte trae el middleware entero (15.6)

`15-validaciones-seguridad.md` §15.6 define `SecurityHeadersMiddleware` con las cuatro
cabeceras y su registro **antes de los endpoints** («para que también las lleven las
respuestas de error»):

```csharp
context.Response.Headers["X-Content-Type-Options"] = "nosniff";
context.Response.Headers["X-Frame-Options"] = "DENY";
context.Response.Headers["Content-Security-Policy"] = "default-src 'self'";
context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
await _next(context);
```

**Ojo, lo avisa el propio apunte:** con `default-src 'self'` se bloquean **los scripts en
línea** de las vistas — y nuestros dos `_Layout.cshtml` tienen uno (el diálogo de
confirmación). La salida que da el temario: «o los pasas a un `.js` o añades
`'unsafe-inline'` a `script-src`, sabiendo que ahí aflojas la defensa». La opción limpia
es mover ese bloque a `wwwroot/js` (donde ya hay `site.js`).

> Nota: `X-XSS-Protection` **no** se pone — el apunte explica que OWASP recomienda no
> enviarla; su ausencia es correcta.

### F-02 — El apunte trae el middleware de límite (15.7)

El §15.7 enseña el `RateLimitMiddleware` de ventana fija (cuenta por IP, cupo, **429** y
`Retry-After`) y su regla por niveles: «general 5 peticiones cada 10 segundos, escritura
20 POST por minuto, autenticación 10 intentos por minuto». La comprobación del laboratorio:
seis peticiones → `200, 200, 200, 200, 429, 429` con `Retry-After: 10`.

El mismo apartado menciona la alternativa nativa (`AddRateLimiter` con ventanas fijas por
clave y `UseRateLimiter`), con su cuadro de reglas por endpoint («cien peticiones cada
quince segundos, diez por minuto en las rutas de acceso y veinte por minuto en los POST»).

> ⚠️ **Hueco:** el código del limitador **nativo** no viene en el apunte (solo sus nombres
> y su tabla de reglas). Lo respaldado al 100 % es el middleware propio del §15.7, que sí
> viene completo. Si prefieres el nativo, conviene pedirle al profesor el ejemplo o la
> firma exacta de sus métodos.

### F-03 — El temario frena la fuerza bruta con el límite, no con el bloqueo (15.7)

Dos datos de la investigación:

1. La defensa que el temario **enseña** contra fuerza bruta es el límite de peticiones
   (F-02, §15.7), que corta antes de que la petición llegue al acceso.
2. El ejemplo `06-ProductosIdentity` llama a `PasswordSignInAsync(..., lockoutOnFailure: false)`
   — **igual que nosotros** — pero ya está preparado para el bloqueo: si `resultado.IsLockedOut`
   escribe «La cuenta está bloqueada por demasiados intentos fallidos». Es decir, la
   interfaz espera el bloqueo aunque el ejemplo no lo active.

**Medida mínima respaldada:** pasar `lockoutOnFailure: true` (es el mismo parámetro que ya
aparece en el material, con otro valor) para que el mensaje del ejemplo cobre vida.

> ⚠️ **Hueco:** los umbrales del bloqueo (`MaxFailedAccessAttempts`,
> `DefaultLockoutTimeSpan`) **no aparecen** en los materiales consultados: ni el ejemplo 06
> ni su `AuthenticationConfig` los fijan. Antes de escribir valores, preguntar al profesor
> (o usar los que traiga Identity por defecto, sin inventar cifras).

### F-04 — El ejemplo de cuentas sí lleva el token en todos sus POST (15.4)

`06-ProductosIdentity/ProductosWeb.Mvc/Controllers/CuentaController.cs` declara, línea a
línea, lo que a nosotros nos falta:

```csharp
[HttpPost("/Account/Login")]
[AllowAnonymous]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Login(LoginInput input)

[HttpPost("/Account/Registro")]
[AllowAnonymous]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Registro(RegistroInput input)
```

Es la regla del §15.4 («en MVC hay que declararlo en **cada** acción de escritura») y de
`03-ProductosFormularios` («cada POST lo exige con `[ValidateAntiForgeryToken]`»). Copiar
esos atributos a nuestras acciones `Login` y `Registro` cierra el hallazgo tal cual.

### F-05 — La regla existe; la propiedad concreta no viene (18.5)

El §18.5 manda «`Secure` para producción» y el §18.2.2 explica que la cookie de sesión
«no lleva `secure` por defecto, ni siquiera cuando la petición llega por HTTPS, así que
**esa marca hay que pedirla en la configuración**». El §18.1.3 documenta el atributo y el
`Set-Cookie ... secure` que produce.

> ⚠️ **Hueco:** ni `05-ProductosEstado/SessionConfig.cs` (idéntico al nuestro) ni el
> `ConfigureApplicationCookie` de `06-ProductosIdentity` fijan `Secure`; **la propiedad
> exacta no aparece en ningún material consultado**. La técnica está respaldada; el nombre
> concreto del miembro del `CookieBuilder` hay que confirmarlo con el profesor antes de
> escribirlo (no lo aporta el temario que he podido leer).

### F-06 y F-10 — La salida del ejemplo: POST con token y sesión vacía (15.4, 18.5)

El ejemplo `06-ProductosIdentity` resuelve **los dos hallazgos de una vez** en su
`CuentaController.Salir`:

```csharp
/// <summary>
/// Cierra la sesión. SignOutAsync borra la cookie de identidad; la sesión de la
/// aplicación (el carrito) es otra cosa, así que se vacía aparte: quien se va deja
/// el carrito vacío para la siguiente visita del mismo navegador.
/// </summary>
[HttpPost("/Account/Salir")]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Salir()
{
    await signInManager.SignOutAsync();
    HttpContext.Session.Clear();
    return RedirectToAction(nameof(Login));
}
```

Su tabla de vistas resume el efecto: «Salida | `POST /Account/Salir` | borra la cookie de
identidad **y vacía el carrito**», y sus tests lo cubren («salida que vacía la sesión»).
La adaptación a FunkoVerse es literal: el mismo bloque en `CuentaController`, `OnPostAsync`
en `Pages/Account/Salir`, y el enlace del menú convertido en formulario con token.

### F-07 — El bloque exacto del §20.1.3

`20-configuracion-entornos.md` §20.1.3 muestra el condicional con las dos líneas:

```csharp
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
```

Nuestro `Program.cs` de Razor Pages ya llama a `UseHttpsRedirection`; el de MVC solo tiene
`UseHsts`. Añadir la línea (o rehacer el bloque como el del apunte) cierra el hallazgo.

### F-08 — La receta completa del ejemplo 11 (25.5)

`soluciones/11-ProductosWeb` lleva el tema 25 entero y sus Dockerfiles traen, en la etapa
de ejecución, los dos ajustes de seguridad del §25.5:

```dockerfile
# Usuario no root, con el /app ya a su nombre (así puede escribir en uploads)
RUN useradd --create-home --uid 10001 appuser \
    && chown -R appuser:appuser /app
USER appuser

# La imagen mínima no trae curl: se instala SOLO para el healthcheck
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1
```

Con ello se corrige además la nota previa de esta auditoría: **el `HEALTHCHECK` sí es
posible**, y el ejemplo avisa de que sin `curl` el contenedor se queda permanentemente
`unhealthy` aunque la aplicación responda bien.

### F-09 — El ejemplo hace exactamente lo mismo (20.6)

`06-ProductosIdentity` siembra sus usuarios con `Clave1234!` escrita en el repositorio y
la pone en su README para recorrer el ejemplo («entra con ana@prueba.com y Clave1234!»).
Nuestro `UserSeeder` sigue ese mismo patrón de laboratorio, que es legítimo para una
práctica: la regla del §20.6 («nunca secretos en el repositorio») aplica a los secretos de
verdad. La medida, por tanto, se queda en **documentar que la semilla es solo de
desarrollo** y no llevarla a producción (hoy ya es así: la siembra solo corre en
Development).

### Resumen de lo que se puede implementar «copiando» del temario

1. **F-04 y F-06 + F-10**: literal del `CuentaController` del ejemplo 06 (5 minutos).
2. **F-07**: literal del §20.1.3 (1 minuto).
3. **F-01**: el middleware del §15.6, con el JS del layout movido a `wwwroot/js`.
4. **F-02**: el middleware del §15.7 con su tabla de reglas por niveles.
5. **F-08**: la receta del ejemplo 11 (usuario + `curl` + `HEALTHCHECK`).
6. **F-03** (mínimo respaldado: `lockoutOnFailure: true`) y **F-05** (la marca `Secure`):
   pendientes de que el profesor confirme los valores/propiedad que no aparecen en los
   materiales.

---

## 8. Estado tras aplicar las medidas

| Hallazgo | Estado | Dónde quedó |
|---|---|---|
| **F-01** Cabeceras | ✅ Aplicado | `FunkoApp.Shared/Middlewares/SecurityHeadersMiddleware.cs` (el del §15.6), registrado en los dos `Program.cs` antes de los endpoints. El `<script>` en línea del `_Layout` pasó a `wwwroot/js/app-dialog.js`: los textos localizados viajan ahora en `data-confirm-text` y `data-close-text` del diálogo (lo que pide el apunte para que `default-src 'self'` no lo bloquee) |
| **F-02** Límite de peticiones | ✅ Aplicado | `FunkoApp.Shared/Middlewares/RateLimitMiddleware.cs` + `Config/RateLimitConfig.cs`, con la sección `RateLimit` y las reglas por niveles del §15.7. Los cupos estrictos viven en `appsettings.json` (mandan en Production); en `appsettings.Development.json` están relajados para poder recorrer la tienda y ejecutar las suites, que martillean la aplicación |
| **F-03** Bloqueo de accesos | ⏳ Pendiente | `lockoutOnFailure: true` y los umbrales de bloqueo esperan la confirmación del profesor |
| **F-04** Antiforgery en MVC | ✅ Aplicado | `[ValidateAntiForgeryToken]` en los POST de `Login` y `Registro` de `CuentaController` (como el ejemplo 06). `AyudanteHttp` y la colección Bruno ya mandaban token, así que nada se rompe |
| **F-05** Cookie `Secure` | ⏳ Pendiente | la marca es obligatoria (18.5), pero la propiedad concreta no aparece en los materiales |
| **F-06** Sesión al salir | ✅ Aplicado | `HttpContext.Session.Clear()` en las dos salidas (la cesta no sobrevive al cierre) |
| **F-07** HTTPS en MVC | ✅ Aplicado | `app.UseHttpsRedirection()` en el bloque de producción de `FunkoApp.Mvc/Program.cs` (§20.1.3) |
| **F-08** Contenedor no root | ✅ Aplicado | Los dos `Dockerfile` llevan `useradd --uid 10001 appuser` + `chown -R appuser /app` + `USER appuser`, `curl` y el `HEALTHCHECK` contra `/health` (receta del ejemplo 11; el `apt-get` va antes del `USER`, que necesita root) |
| **F-09** Credenciales sembradas | ✅ Documentado | Igual que el ejemplo 06: semilla de laboratorio, solo Development |
| **F-10** Salida por GET | ✅ Aplicado | La salida es **POST con token** en las dos visiones (handler `OnPostAsync` y acción `[HttpPost]`), y el menú la lanza con un formulario. Ninguna prueba ni petición de Bruno usaba la salida por GET |

**Pruebas:** `dotnet test` → **145/145 en verde** (los 140 anteriores más 5 nuevos:
`SecurityHeadersMiddlewareTests` y `RateLimitMiddlewareTests`).

**Comprobaciones manuales pendientes** (las del §5, ahora sobre la app en marcha):

```bash
# Cabeceras (F-01) y límite (F-02). El 429 del reto se ve en Production, donde mandan
# los cupos estrictos; en Development están relajados a propósito.
ASPNETCORE_ENVIRONMENT=Production dotnet run --project FunkoApp/FunkoApp.RazorPages --no-launch-profile
curl -i http://localhost:5044/ | findstr /i "x-frame-options content-security"
for /l %i in (1,1,6) do curl -i -s -o NUL -w "%%{http_code}\n" http://localhost:5044/Account/Login

# Salida por POST (F-10): el GET ya no desconecta
curl -i http://localhost:5044/Account/Salir
```

Y falta verificar la imagen Docker (F-08) con `docker build`/`docker run` y su `docker ps`
en `(healthy)`, que exige Docker en marcha.
