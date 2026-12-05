# Aerolínea VIP · ASP.NET Core 9 (asíncrono) · SQL Server + MongoDB
Primera entrega — Segundo Parcial · Grupo 02 · Desarrollo Web (ESPE)


| Motor | Base | Qué guarda |
|---|---|---|
| SQL Server | `AerolineaCore_Identity` | Solo Identity: AspNetUsers, AspNetRoles, AspNetUserRoles… |
| MongoDB | `AerolineaVIP_MongoBD` | catalogos, aeropuertos, rutas, aeronaves, vuelos, pasajeros, itinerarios, reservas, asignaciones, compras, datosEmisor |


### Usuarios creados por código (Data/InicializadorIdentity.cs)
| Usuario | Contraseña | Rol |
|---|---|---|
| superadmin | Super123* | Superusuario |
| admin | Admin123* | Administrador |
| counter1 | Counter123* | Counter |
| pasajero1 | Pasajero123* | Pasajero |

Tarjetas de prueba: `4111111111111111` (aprobada) · `4111111111110000` (rechazada) · vencimiento `12/28` · CVV `123`.

## 2. Cambios de conexión (Program.cs y appsettings.json)
**appsettings.json**
```json
"ConnectionStrings": { "DefaultConnection": "Server=.;Database=AerolineaCore_Identity;User Id=sa;Password=123;MultipleActiveResultSets=true;TrustServerCertificate=True" },
"MongoDb": { "ConnectionString": "mongodb://localhost:27017", "DatabaseName": "AerolineaVIP_MongoBD" }
```
Si su SQL Server tiene instancia con nombre: `Server=.\\SQLEXPRESS`.

**Program.cs**: (1) `ApplicationDbContext` con `UseSqlServer` solo para Identity; (2) `IMongoClient`, `IMongoDatabase` y `AerolineaMongoContext` como Singleton; (3) `AddDefaultIdentity<IdentityUser>().AddRoles<IdentityRole>()`; (4) Google si hay claves; (5) `AddDistributedMemoryCache` + `AddSession` (selección de asientos); (6) al iniciar: `MigrateAsync()` + `InicializadorIdentity.InicializarAsync()`.

## 3. Login federado con Google (MOD-13)
Las claves NO van en appsettings.json. Clic derecho en el proyecto > **Administrar secretos de usuario**:
```json
{ "Authentication": { "Google": { "ClientId": "xxx.apps.googleusercontent.com", "ClientSecret": "xxx" } } }
```
En Google Cloud Console > Credenciales > ID de cliente OAuth (Aplicación web), URI de redirección: `http://localhost:5096/signin-google`. Sin claves, la app funciona igual y el botón no aparece. Las cuentas nuevas por Google entran con el rol **Pasajero**.

## 4 Segunda entrega: pruebas (Fase 5)
- Carpeta `Pruebas/`: proyecto xUnit `AerolineaVIP.Pruebas`, matriz `MatrizCasosPrueba.md` y guía `Pruebas/README.md`.
- Unitarias PU-01 a PU-08 sin base de datos; integración CP-001 a CP-032 contra copias de prueba de las dos bases.
- Correcciones para cumplir las instrucciones de la segunda entrega: sin serialización (la reserva viaja en campos ocultos; los destinos se filtran con `data-origenes`), `public partial class Program` para `WebApplicationFactory`, logout con `method="post"`, ganador determinista ante dos reservas simultáneas del mismo asiento. El login federado funcional es Google (con Microsoft no se pudo iniciar sesión con el correo institucional; su código queda opcional y solo se activa si hay claves).

- Agregado para cumplir la segunda entrega: constancia de check-in en Comprobantes (MOD-08: comprobantes de compra **y** de check-in), edición de usuarios (MOD-10: CRUD de usuarios) y `[MetadataType]` junto a `[ModelMetadataType]` en las clases parciales de validación.

## 10. Fuera de esta entrega
Auditoría, bloqueo avanzado de asientos, Fase 6 y validación QA.
