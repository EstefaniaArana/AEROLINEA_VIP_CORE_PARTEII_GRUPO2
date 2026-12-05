using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;

var builder = WebApplication.CreateBuilder(args);

//************* 1) SQL SERVER: SOLO IDENTITY (base AerolineaCore_Identity) *************
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

//************* 2) MONGODB: DATOS DE LA AEROLÍNEA (base AerolineaVIP_MongoBD) *************
var mongoConexion = builder.Configuration["MongoDb:ConnectionString"]
    ?? throw new InvalidOperationException("Falta MongoDb:ConnectionString en appsettings.json.");
var mongoBase = builder.Configuration["MongoDb:DatabaseName"]
    ?? throw new InvalidOperationException("Falta MongoDb:DatabaseName en appsettings.json.");

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConexion));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(mongoBase));
builder.Services.AddSingleton<AerolineaMongoContext>();

// MVC: solo se exigen los [Required] que están en las clases de metadatos
builder.Services.AddControllersWithViews(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

//******************** 3) IDENTITY CON ROLES *********************************
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 3;
    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = false;
})
.AddRoles<IdentityRole>()                       // habilita RoleManager y [Authorize(Roles = ...)]
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Identity/Account/Login";
    o.AccessDeniedPath = "/Identity/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // RNF-003: la sesión expira por inactividad
    o.SlidingExpiration = true;
});

//******************** 4) LOGIN FEDERADO (MOD-13): MICROSOFT y GOOGLE *********************
// Claves en "Administrar secretos de usuario" (o appsettings.json). Si faltan, la app funciona sin ese botón.
var autenticacion = builder.Services.AddAuthentication();

// Microsoft (Entra ID): Id. de aplicación cliente + Valor del secreto (guía de login federado)
var microsoftId = builder.Configuration["MicrosoftClientId"];
var microsoftSecreto = builder.Configuration["MicrosoftSecretId"];
if (!string.IsNullOrEmpty(microsoftId) && !string.IsNullOrEmpty(microsoftSecreto))
{
    autenticacion.AddMicrosoftAccount(opciones =>
    {
        opciones.ClientId = microsoftId;
        opciones.ClientSecret = microsoftSecreto;
    });
}

// Google (opcional)
var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecreto = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrEmpty(googleId) && !string.IsNullOrEmpty(googleSecreto))
{
    autenticacion.AddGoogle(opciones =>
    {
        opciones.ClientId = googleId;
        opciones.ClientSecret = googleSecreto;
    });
}

var app = builder.Build();

//************** Migración de Identity + roles y usuarios iniciales por código **************
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();   // crea las tablas AspNet* si faltan
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "No se pudieron aplicar las migraciones de Identity.");
    }
    try
    {
        await InicializadorIdentity.InicializarAsync(services);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "No se pudieron crear los roles/usuarios iniciales.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

await app.RunAsync();

// Permite que el proyecto de pruebas (Pruebas/AerolineaVIP.Pruebas) levante la aplicación
// con WebApplicationFactory<Program> para las pruebas de integración.
public partial class Program { }
