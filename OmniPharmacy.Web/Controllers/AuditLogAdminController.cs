using OmniPharmacy.Web.Authorization;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("AUDIT:VIEW")]
    public class AuditLogAdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AuditLogAdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? actionFilter, string? search)
        {
            ViewData["Title"] = "Nhật Ký Kiểm Toán (Audit Trail)";
            var query = _context.AuditLogs.AsNoTracking().Include(a => a.User).AsQueryable();

            if (!string.IsNullOrWhiteSpace(actionFilter) && actionFilter != "ALL")
            {
                query = query.Where(a => a.Action.Contains(actionFilter));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(a => a.TableName.ToLower().Contains(s) || a.RecordId.ToLower().Contains(s) || (a.User != null && a.User.FullName.ToLower().Contains(s)));
            }

            var logs = await query.OrderByDescending(a => a.ChangedAt).Take(100).ToListAsync();
            ViewBag.CurrentAction = actionFilter ?? "ALL";
            ViewBag.CurrentSearch = search;
            return View(logs);
        }
    }
}
