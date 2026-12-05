using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // PANTALLA 20 (usuarios): consulta y administración de cuentas (SQL Server - Identity) + su historial (MongoDB)
    [Authorize(Roles = RolesSistema.Admins)]
    public class UsuariosController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly AerolineaMongoContext _context;

        public UsuariosController(UserManager<IdentityUser> userManager, AerolineaMongoContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        // GET: Usuarios  -> @model List<IdentityUser>
        public async Task<IActionResult> Index(string? buscar)
        {
            var consulta = _userManager.Users;
            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(u => u.UserName!.Contains(buscar) || u.Email!.Contains(buscar));
            var usuarios = await consulta.OrderBy(u => u.UserName).ToListAsync();

            // Diccionario usuario -> roles (texto)
            var roles = new Dictionary<string, string>();
            foreach (var u in usuarios)
                roles[u.Id] = string.Join(", ", await _userManager.GetRolesAsync(u));

            ViewBag.Roles = roles;
            ViewBag.Buscar = buscar;
            return View(usuarios);
        }

        // GET: Usuarios/Historial/{id}  -> @model List<Reserva> del usuario
        public async Task<IActionResult> Historial(string? id)
        {
            var usuario = id == null ? null : await _userManager.FindByIdAsync(id);
            if (usuario == null) return NotFound();
            var reservas = await _context.Reservas.Find(r => r.UsuarioId == id).SortByDescending(r => r.IdSql).ToListAsync();
            ViewBag.Usuario = usuario.UserName;
            return View(await _context.EnlazarReservasAsync(reservas));
        }

        // GET: Usuarios/Edit/{id}  -> @model IdentityUser  (MOD-10: actualizar datos de la cuenta)
        public async Task<IActionResult> Edit(string? id)
        {
            var usuario = id == null ? null : await _userManager.FindByIdAsync(id);
            if (usuario == null) return NotFound();
            if (!await PuedeEditarAsync(usuario))
            {
                TempData["Error"] = "Solo el Superusuario puede editar cuentas de Superusuario o Administrador.";
                return RedirectToAction(nameof(Index));
            }
            ViewBag.Bloqueado = usuario.LockoutEnd != null && usuario.LockoutEnd > DateTimeOffset.UtcNow;
            return View(usuario);
        }

        // POST: Usuarios/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,UserName,Email,PhoneNumber")] IdentityUser datos, bool bloqueado)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null || id != datos.Id) return NotFound();
            if (!await PuedeEditarAsync(usuario))
                return Forbid();

            // Validación en el servidor (IdentityUser no trae Data Annotations)
            if (string.IsNullOrWhiteSpace(datos.UserName) || datos.UserName.Trim().Length < 3)
                ModelState.AddModelError("UserName", "El usuario debe tener al menos 3 caracteres.");
            if (string.IsNullOrWhiteSpace(datos.Email) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(datos.Email))
                ModelState.AddModelError("Email", "Correo no válido.");
            if (!string.IsNullOrWhiteSpace(datos.PhoneNumber) && !System.Text.RegularExpressions.Regex.IsMatch(datos.PhoneNumber, @"^\+?[0-9 ]{7,15}$"))
                ModelState.AddModelError("PhoneNumber", "Teléfono no válido (7 a 15 dígitos).");
            if (bloqueado && usuario.UserName == User.Identity?.Name)
                ModelState.AddModelError("", "No puede bloquear su propia cuenta.");

            if (ModelState.IsValid)
            {
                usuario.UserName = datos.UserName!.Trim();
                usuario.Email = datos.Email!.Trim();
                usuario.PhoneNumber = string.IsNullOrWhiteSpace(datos.PhoneNumber) ? null : datos.PhoneNumber.Trim();
                var resultado = await _userManager.UpdateAsync(usuario);   // valida usuario único
                if (resultado.Succeeded)
                {
                    await _userManager.SetLockoutEnabledAsync(usuario, true);
                    await _userManager.SetLockoutEndDateAsync(usuario, bloqueado ? DateTimeOffset.MaxValue : null);
                    TempData["Ok"] = "Usuario " + usuario.UserName + " actualizado.";
                    return RedirectToAction(nameof(Index));
                }
                foreach (var e in resultado.Errors)
                    ModelState.AddModelError("", e.Description);
            }
            ViewBag.Bloqueado = bloqueado;
            return View(datos);
        }

        // El Administrador no edita cuentas con roles elevados; el Superusuario edita todas
        private async Task<bool> PuedeEditarAsync(IdentityUser usuario) =>
            User.IsInRole(RolesSistema.Superusuario)
            || !(await _userManager.IsInRoleAsync(usuario, RolesSistema.Superusuario) || await _userManager.IsInRoleAsync(usuario, RolesSistema.Administrador));

        // POST: Usuarios/Eliminar  (solo Superusuario)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RolesSistema.Superusuario)]
        public async Task<IActionResult> Eliminar(string id)
        {
            var usuario = await _userManager.FindByIdAsync(id);
            if (usuario == null)
                TempData["Error"] = "No se encontró el usuario.";
            else if (usuario.UserName == User.Identity?.Name)
                TempData["Error"] = "No puede eliminar su propia cuenta.";
            else if (await _userManager.IsInRoleAsync(usuario, RolesSistema.Superusuario))
                TempData["Error"] = "No se elimina a un Superusuario.";
            else if (await _context.Reservas.CountDocumentsAsync(r => r.UsuarioId == id) > 0)
                TempData["Error"] = "No se puede eliminar: el usuario tiene reservas (integridad referencial).";
            else
            {
                var r = await _userManager.DeleteAsync(usuario);
                TempData[r.Succeeded ? "Ok" : "Error"] = r.Succeeded ? "Usuario eliminado." : string.Join(" ", r.Errors.Select(e => e.Description));
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
