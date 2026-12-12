using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Capa de presentación: ASP.NET Core MVC 10 + Razor (DN01, tabla 3)
builder.Services.AddControllersWithViews(o =>
{
    // Protección antifalsificación en todos los formularios (DN01, Seguridad)
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    // Solo los campos marcados con [Required] son obligatorios (teléfono, sitio, dirección… son opcionales)
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

// Almacén en memoria con datos ficticios. En la fase de datos se reemplaza por EF Core 10 + PostgreSQL 17.
builder.Services.AddSingleton<IAlmacen, AlmacenEnMemoria>();

// Sesión con cookie Secure/HttpOnly e inactividad de 30 minutos (RQNF-001 a RQNF-004)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Cuenta/IniciarSesion";
        o.LogoutPath = "/Cuenta/CerrarSesion";
        o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.Cookie.Name = "MTAlvarado.Sesion";
    });

// Autorización por operación (HU-003)
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Propietario", p => p.RequireRole("Propietario"));
    o.AddPolicy("Registro", p => p.RequireRole("Propietario", "Secretaria"));
    o.AddPolicy("Tecnico", p => p.RequireRole("Propietario", "ResponsableTecnico"));
});

var app = builder.Build();

// Los formularios envían números con punto decimal (input type=number); se enlazan con cultura invariable
// y las vistas muestran montos y fechas con formato de Costa Rica mediante Formato.cs (RQNF-010 a RQNF-013).
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture),
    SupportedCultures = new[] { CultureInfo.InvariantCulture },
    SupportedUICultures = new[] { CultureInfo.InvariantCulture }
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Inicio/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Inicio}/{action=Index}/{id?}");

app.Run();
