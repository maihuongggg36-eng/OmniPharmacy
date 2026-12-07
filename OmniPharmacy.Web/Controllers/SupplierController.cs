using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Domain.Interfaces;
using OmniPharmacy.Infrastructure.Data;
using OmniPharmacy.Web.Attributes;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [OmniPharmacy.Web.Authorization.HasPermission("SUPPLIER:VIEW")]
    public class SupplierController : Controller
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles,
            WriteIndented = false
        };

        private static string SerializeEntity(object? obj)
        {
            if (obj == null) return "{}";
            try { return JsonSerializer.Serialize(obj, _jsonOptions); }
            catch { return "{}"; }
        }

        private readonly IUnitOfWork _unitOfWork;
        private readonly ApplicationDbContext _context;

        public SupplierController(IUnitOfWork unitOfWork, ApplicationDbContext context)
        {
            _unitOfWork = unitOfWork;
            _context = context;
        }

        // =========================================================================
        // 1. GET: /Supplier/Index
        // =========================================================================
        [HttpGet]
        [HasPermission("SUPPLIER.VIEW")]
        public async Task<IActionResult> Index(string? searchTerm, string? statusFilter, int page = 1, int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 10;

            var query = _context.Suppliers
                .Include(s => s.Receipts)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(s =>
                    s.SupplierCode.ToLower().Contains(term) ||
                    s.Name.ToLower().Contains(term) ||
                    s.Phone.ToLower().Contains(term) ||
                    (s.TaxCode != null && s.TaxCode.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                if (statusFilter.ToUpper() == "ACTIVE")
                    query = query.Where(s => s.IsActive);
                else if (statusFilter.ToUpper() == "INACTIVE")
                    query = query.Where(s => !s.IsActive);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(s => s.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new SupplierDto
                {
                    Id = s.Id,
                    SupplierCode = s.SupplierCode,
                    Name = s.Name,
                    TaxCode = s.TaxCode,
                    Phone = s.Phone,
                    Email = s.Email,
                    Address = s.Address,
                    IsActive = s.IsActive,
                    ReceiptsCount = s.Receipts.Count,
                    CreatedAt = s.CreatedAt
                })
                .ToListAsync();

            var viewModel = new SupplierListViewModel
            {
                Items = items,
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                StatusFilter = statusFilter
            };

            return View(viewModel);
        }

        // =========================================================================
        // 2. GET: /Supplier/Create
        // =========================================================================
        [HttpGet]
        [HasPermission("SUPPLIER.CREATE")]
        public IActionResult Create()
        {
            return View(new SupplierCreateUpdateDto());
        }

        // =========================================================================
        // 3. POST: /Supplier/Create
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SUPPLIER.CREATE")]
        public async Task<IActionResult> Create(SupplierCreateUpdateDto model)
        {
            if (await _context.Suppliers.AnyAsync(s => s.SupplierCode.ToLower() == model.SupplierCode.Trim().ToLower()))
            {
                ModelState.AddModelError("SupplierCode", "Mã nhà cung cấp này đã tồn tại trong hệ thống.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var supplier = new Supplier
            {
                SupplierCode = model.SupplierCode.Trim().ToUpper(),
                Name = model.Name.Trim(),
                TaxCode = model.TaxCode?.Trim(),
                Phone = model.Phone.Trim(),
                Email = model.Email?.Trim(),
                Address = model.Address?.Trim(),
                IsActive = model.IsActive
            };

            await _unitOfWork.Repository<Supplier>().AddAsync(supplier);
            await LogAuditAsync("suppliers", supplier.Id.ToString(), "CREATE", null, SerializeEntity(supplier));
            await _unitOfWork.CommitAsync();

            TempData["SuccessMessage"] = $"Thêm mới nhà cung cấp '{supplier.Name}' ({supplier.SupplierCode}) thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 4. GET: /Supplier/Edit/{id}
        // =========================================================================
        [HttpGet]
        [HasPermission("SUPPLIER.UPDATE")]
        public async Task<IActionResult> Edit(Guid id)
        {
            var supplier = await _unitOfWork.Repository<Supplier>().GetByIdAsync(id);
            if (supplier == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy nhà cung cấp.";
                return RedirectToAction(nameof(Index));
            }

            var model = new SupplierCreateUpdateDto
            {
                Id = supplier.Id,
                SupplierCode = supplier.SupplierCode,
                Name = supplier.Name,
                TaxCode = supplier.TaxCode,
                Phone = supplier.Phone,
                Email = supplier.Email,
                Address = supplier.Address,
                IsActive = supplier.IsActive
            };

            return View(model);
        }

        // =========================================================================
        // 5. POST: /Supplier/Edit/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SUPPLIER.UPDATE")]
        public async Task<IActionResult> Edit(Guid id, SupplierCreateUpdateDto model)
        {
            if (id != model.Id) return BadRequest();

            if (await _context.Suppliers.AnyAsync(s => s.Id != id && s.SupplierCode.ToLower() == model.SupplierCode.Trim().ToLower()))
            {
                ModelState.AddModelError("SupplierCode", "Mã nhà cung cấp đã trùng với một đơn vị khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var supplier = await _unitOfWork.Repository<Supplier>().GetByIdAsync(id);
            if (supplier == null)
            {
                TempData["ErrorMessage"] = "Nhà cung cấp không tồn tại.";
                return RedirectToAction(nameof(Index));
            }

            var oldVal = SerializeEntity(supplier);

            supplier.SupplierCode = model.SupplierCode.Trim().ToUpper();
            supplier.Name = model.Name.Trim();
            supplier.TaxCode = model.TaxCode?.Trim();
            supplier.Phone = model.Phone.Trim();
            supplier.Email = model.Email?.Trim();
            supplier.Address = model.Address?.Trim();
            supplier.IsActive = model.IsActive;

            _unitOfWork.Repository<Supplier>().Update(supplier);
            await LogAuditAsync("suppliers", supplier.Id.ToString(), "UPDATE", oldVal, SerializeEntity(supplier));
            await _unitOfWork.CommitAsync();

            TempData["SuccessMessage"] = $"Cập nhật nhà cung cấp '{supplier.Name}' thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 6. POST: /Supplier/Delete/{id} (Soft delete)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SUPPLIER.DELETE")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var supplier = await _unitOfWork.Repository<Supplier>().GetByIdAsync(id);
            if (supplier == null)
            {
                return Json(new { success = false, message = "Không tìm thấy nhà cung cấp." });
            }

            supplier.IsActive = false;
            _unitOfWork.Repository<Supplier>().Update(supplier);
            await LogAuditAsync("suppliers", supplier.Id.ToString(), "DELETE", null, SerializeEntity(new { IsActive = false }));
            await _unitOfWork.CommitAsync();

            return Json(new { success = true, message = $"Đã ngừng hợp tác với nhà cung cấp '{supplier.Name}'." });
        }

        private async Task LogAuditAsync(string table, string recordId, string action, string? oldVal, string? newVal)
        {
            try
            {
                var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                Guid? userId = Guid.TryParse(userIdStr, out var g) ? g : null;

                var audit = new AuditLog
                {
                    TableName = table,
                    RecordId = recordId,
                    Action = action,
                    ChangedBy = userId,
                    ChangedAt = DateTimeOffset.UtcNow,
                    OldValues = oldVal,
                    NewValues = newVal,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                };

                await _unitOfWork.Repository<AuditLog>().AddAsync(audit);
            }
            catch { }
        }
    }
}
