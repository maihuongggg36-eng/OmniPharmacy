using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text;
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
    [OmniPharmacy.Web.Authorization.HasPermission("WAREHOUSE:VIEW")]
    public class WarehouseController : Controller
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

        public WarehouseController(IUnitOfWork unitOfWork, ApplicationDbContext context)
        {
            _unitOfWork = unitOfWork;
            _context = context;
        }

        // =========================================================================
        // 1. TỒN KHO: GET /Warehouse/Inventory
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.VIEW")]
        public async Task<IActionResult> Inventory(string? searchTerm, Guid? categoryId, string? stockStatus, bool nearExpiryOnly = false, int page = 1, int pageSize = 15)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 15;

            var baseQuery = _context.Medicines
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .AsNoTracking()
                .AsQueryable();

            // Tìm kiếm
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                baseQuery = baseQuery.Where(m =>
                    m.Code.ToLower().Contains(term) ||
                    m.Name.ToLower().Contains(term) ||
                    m.ActiveIngredient.ToLower().Contains(term) ||
                    m.RegistrationNo.ToLower().Contains(term));
            }

            // Lọc danh mục
            if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            {
                baseQuery = baseQuery.Where(m => m.CategoryId == categoryId.Value);
            }

            // Lọc thuốc sắp hết hạn (< 90 ngày)
            var thresholdDate = DateTime.UtcNow.AddDays(90);
            if (nearExpiryOnly)
            {
                baseQuery = baseQuery.Where(m => m.Batches.Any(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate <= thresholdDate));
            }

            // Lấy danh sách thuốc cơ bản
            var medicines = await baseQuery
                .OrderBy(m => m.Name)
                .ToListAsync();

            var nowUtc = DateTime.UtcNow;

            // Chuyển sang DTOs và tính toán tồn kho tổng hợp
            var allItems = medicines.Select(m =>
            {
                var activeBatches = m.Batches
                    .Where(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > nowUtc)
                    .OrderBy(b => b.ExpDate) // FEFO
                    .ToList();

                var totalQty = activeBatches.Sum(b => b.RemainingQuantity);
                var baseUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
                var baseUnitCost = baseUnit?.CostPrice ?? 0m;
                var totalVal = activeBatches.Sum(b => b.RemainingQuantity * b.PurchasePrice);

                var nearExpCount = activeBatches.Count(b => b.ExpDate <= thresholdDate);
                var nearestExp = activeBatches.FirstOrDefault()?.ExpDate;

                string status = "IN_STOCK";
                if (totalQty <= 0)
                {
                    status = "OUT_OF_STOCK";
                }
                else if (totalQty <= 50)
                {
                    status = "LOW_STOCK";
                }

                return new InventoryItemDto
                {
                    MedicineId = m.Id,
                    Code = m.Code,
                    Name = m.Name,
                    CategoryName = m.Category.Name,
                    ActiveIngredient = m.ActiveIngredient,
                    Manufacturer = m.Manufacturer,
                    IsInHouseBaked = IsInHouseCake(m.Manufacturer),
                    BaseUnitName = baseUnit?.UnitName ?? "Cái",
                    TotalRemainingQuantity = totalQty,
                    TotalValue = totalVal,
                    ActiveBatchesCount = activeBatches.Count,
                    NearExpiryBatchesCount = nearExpCount,
                    NearestExpDate = nearestExp,
                    StockStatus = status,
                    Batches = activeBatches.Select(b => new InventoryBatchDto
                    {
                        BatchId = b.Id,
                        BatchNumber = b.BatchNumber,
                        MfgDate = b.MfgDate,
                        ExpDate = b.ExpDate,
                        RemainingQuantity = b.RemainingQuantity,
                        PurchasePrice = b.PurchasePrice
                    }).ToList()
                };
            }).ToList();

            // Thống kê nhanh toàn bộ kho
            var totalCountAll = allItems.Count;
            var lowCount = allItems.Count(i => i.StockStatus == "LOW_STOCK");
            var outCount = allItems.Count(i => i.StockStatus == "OUT_OF_STOCK");
            var nearExpCountAll = allItems.Count(i => i.NearExpiryBatchesCount > 0);

            // Lọc theo tình trạng tồn kho nếu có
            if (!string.IsNullOrWhiteSpace(stockStatus) && stockStatus != "ALL")
            {
                allItems = allItems.Where(i => i.StockStatus == stockStatus.ToUpper()).ToList();
            }

            var totalCount = allItems.Count;
            var pagedItems = allItems.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var categories = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOptionDto { Id = c.Id, Name = c.Name })
                .ToListAsync();

            var viewModel = new InventoryListViewModel
            {
                Items = pagedItems,
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                CategoryId = categoryId,
                StockStatus = stockStatus,
                NearExpiryOnly = nearExpiryOnly,
                Categories = categories,
                TotalMedicinesCount = totalCountAll,
                LowStockCount = lowCount,
                OutOfStockCount = outCount,
                NearExpiryCount = nearExpCountAll
            };

            return View(viewModel);
        }

        // =========================================================================
        // 2. XUẤT BÁO CÁO TỒN KHO RA CSV/EXCEL: GET /Warehouse/ExportInventory
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.VIEW")]
        public async Task<IActionResult> ExportInventory()
        {
            var medicines = await _context.Medicines
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .AsNoTracking()
                .OrderBy(m => m.Name)
                .ToListAsync();

            var sb = new StringBuilder();
            // Thêm BOM UTF-8 để Excel hiển thị tiếng Việt chuẩn
            sb.Append('\uFEFF');
            sb.AppendLine("Mã thuốc,Tên thuốc / Biệt dược,Danh mục,Hoạt chất,Đơn vị cơ sở,Tồn kho khả dụng,Số lô đang bán,Hạn sử dụng gần nhất,Tình trạng tồn");

            var nowUtc = DateTime.UtcNow;
            foreach (var m in medicines)
            {
                var activeBatches = m.Batches.Where(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > nowUtc).OrderBy(b => b.ExpDate).ToList();
                var totalQty = activeBatches.Sum(b => b.RemainingQuantity);
                var baseUnit = (m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault())?.UnitName ?? "Cái";
                var nearestExp = activeBatches.FirstOrDefault()?.ExpDate.ToString("dd/MM/yyyy") ?? "—";
                
                string status = totalQty <= 0 ? "Hết hàng" : (totalQty <= 50 ? "Sắp hết hàng" : "Còn hàng");

                sb.AppendLine($"\"{m.Code}\",\"{m.Name}\",\"{m.Category.Name}\",\"{m.ActiveIngredient}\",\"{baseUnit}\",{totalQty},{activeBatches.Count},\"{nearestExp}\",\"{status}\"");
            }

            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var fileName = $"BaoCaoTonKho_OmniPharmacy_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        // =========================================================================
        // 3. DANH SÁCH PHIẾU NHẬP: GET /Warehouse/Receipts
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.VIEW")]
        public async Task<IActionResult> Receipts(string? searchTerm, Guid? supplierId, DateTime? fromDate, DateTime? toDate, string? status, int page = 1, int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 10;

            var query = _context.WarehouseReceipts
                .Include(r => r.Supplier)
                .Include(r => r.Creator)
                .Include(r => r.Details)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(r => r.ReceiptCode.ToLower().Contains(term) || (r.Note != null && r.Note.ToLower().Contains(term)));
            }

            if (supplierId.HasValue && supplierId.Value != Guid.Empty)
            {
                query = query.Where(r => r.SupplierId == supplierId.Value);
            }

            if (fromDate.HasValue)
            {
                var fromUtc = fromDate.Value.Date.ToUniversalTime();
                query = query.Where(r => r.ReceiptDate >= fromUtc);
            }

            if (toDate.HasValue)
            {
                var toUtc = toDate.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime();
                query = query.Where(r => r.ReceiptDate <= toUtc);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(r => r.Status == status.ToUpper());
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(r => r.ReceiptDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new WarehouseReceiptListItemDto
                {
                    Id = r.Id,
                    ReceiptCode = r.ReceiptCode,
                    ReceiptType = r.ReceiptType,
                    ReceiptDate = r.ReceiptDate,
                    SupplierName = r.ReceiptType == "IN_HOUSE_BAKE"
                        ? "Bếp Bánh Hương Cake (Tự làm)"
                        : (r.Supplier != null ? r.Supplier.Name : "Nhà cung cấp vãng lai"),
                    CreatorName = r.Creator.FullName ?? r.Creator.Username,
                    ImporterName = r.ImporterName ?? (r.Creator.FullName ?? r.Creator.Username),
                    TotalAmount = r.TotalAmount,
                    Status = r.Status,
                    Note = r.Note,
                    ItemsCount = r.Details.Count
                })
                .ToListAsync();

            var suppliers = await _context.Suppliers
                .Where(s => s.IsActive)
                .OrderBy(s => s.Name)
                .Select(s => new SupplierOptionDto { Id = s.Id, SupplierCode = s.SupplierCode, Name = s.Name })
                .ToListAsync();

            var viewModel = new WarehouseReceiptListViewModel
            {
                Items = items,
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                SupplierId = supplierId,
                FromDate = fromDate,
                ToDate = toDate,
                Status = status,
                Suppliers = suppliers
            };

            return View(viewModel);
        }

        // =========================================================================
        // 4. TẠO PHIẾU NHẬP: GET /Warehouse/CreateReceipt
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.IMPORT")]
        public async Task<IActionResult> CreateReceipt(Guid? medicineId = null)
        {
            var model = new WarehouseReceiptCreateDto
            {
                ReceiptDate = DateTime.Today,
                PreselectedMedicineId = medicineId
            };

            await PopulateCreateReceiptViewDataAsync(model, medicineId);
            return View(model);
        }

        // =========================================================================
        // 5. TẠO PHIẾU NHẬP: POST /Warehouse/CreateReceipt
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("WAREHOUSE.IMPORT")]
        public async Task<IActionResult> CreateReceipt(WarehouseReceiptCreateDto model)
        {
            // Kiểm tra người nhập & chữ ký
            if (string.IsNullOrWhiteSpace(model.ImporterName))
            {
                ModelState.AddModelError(nameof(model.ImporterName), "Vui lòng nhập họ tên người nhập kho.");
            }
            if (string.IsNullOrWhiteSpace(model.ImporterSignature) || !model.ImporterSignature.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.ImporterSignature), "Vui lòng ký tên xác nhận người nhập kho trước khi hoàn tất.");
            }

            // Kiểm tra danh sách mặt hàng
            if (model.Items == null || model.Items.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Phiếu nhập kho bắt buộc phải có ít nhất 1 mặt hàng.");
            }
            else
            {
                for (int i = 0; i < model.Items.Count; i++)
                {
                    var item = model.Items[i];
                    if (item.MedicineId == Guid.Empty)
                    {
                        ModelState.AddModelError($"Items[{i}].MedicineId", "Vui lòng chọn bánh / nguyên liệu ở dòng " + (i + 1));
                    }
                    if (item.UnitId == Guid.Empty)
                    {
                        ModelState.AddModelError($"Items[{i}].UnitId", "Vui lòng chọn đơn vị tính ở dòng " + (i + 1));
                    }
                    if (string.IsNullOrWhiteSpace(item.BatchNumber))
                    {
                        ModelState.AddModelError($"Items[{i}].BatchNumber", "Số lô không được để trống ở dòng " + (i + 1));
                    }
                    if (item.ExpDate <= item.MfgDate)
                    {
                        ModelState.AddModelError($"Items[{i}].ExpDate", $"Hạn sử dụng ({item.ExpDate:dd/MM/yyyy}) phải sau ngày sản xuất ({item.MfgDate:dd/MM/yyyy}) ở dòng {i + 1}.");
                    }
                    if (item.Quantity <= 0)
                    {
                        ModelState.AddModelError($"Items[{i}].Quantity", "Số lượng nhập phải lớn hơn 0 ở dòng " + (i + 1));
                    }
                    if (item.UnitPrice < 0)
                    {
                        ModelState.AddModelError($"Items[{i}].UnitPrice", "Đơn giá không được âm ở dòng " + (i + 1));
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateCreateReceiptViewDataAsync(model, model.PreselectedMedicineId);
                return View(model);
            }

            // Lấy ID người lập phiếu từ Claims
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdStr, out var creatorId))
            {
                var adminUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
                creatorId = adminUser?.Id ?? Guid.Empty;
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                // 1. Tự sinh mã phiếu nhập theo định dạng PN-YYYYMMDD-XXX (tránh trùng mã)
                var todayPrefix = $"PN-{DateTime.Today:yyyyMMdd}-";
                var seq = await _context.WarehouseReceipts.CountAsync(r => r.ReceiptCode.StartsWith(todayPrefix)) + 1;
                string receiptCode;
                do
                {
                    receiptCode = $"{todayPrefix}{seq:D3}";
                    seq++;
                } while (await _context.WarehouseReceipts.AnyAsync(r => r.ReceiptCode == receiptCode));

                decimal totalReceiptAmount = model.Items!.Sum(i => i.Quantity * i.UnitPrice);

                var receipt = new WarehouseReceipt
                {
                    ReceiptCode = receiptCode,
                    ReceiptType = "IMPORT_SUPPLIER",
                    SupplierId = model.SupplierId,
                    CreatedBy = creatorId,
                    ReceiptDate = DateTime.SpecifyKind(model.ReceiptDate, DateTimeKind.Utc),
                    TotalAmount = totalReceiptAmount,
                    Note = model.Note?.Trim(),
                    Status = "COMPLETED",
                    ImporterName = model.ImporterName.Trim(),
                    ImporterSignature = model.ImporterSignature.Trim()
                };

                await _unitOfWork.Repository<WarehouseReceipt>().AddAsync(receipt);
                await _unitOfWork.CommitAsync();

                // 2. Duyệt từng dòng chi tiết, cập nhật hoặc tạo mới MedicineBatch
                foreach (var item in model.Items!)
                {
                    var unit = await _context.MedicineUnits.FirstOrDefaultAsync(u => u.Id == item.UnitId);
                    if (unit == null)
                    {
                        throw new Exception($"Không tìm thấy đơn vị tính ID: {item.UnitId}");
                    }

                    // Quy đổi số lượng nhập sang đơn vị cơ sở
                    var quantityInBaseUnit = item.Quantity * unit.ConversionRate;
                    var baseUnitPrice = unit.ConversionRate > 0 ? (item.UnitPrice / unit.ConversionRate) : item.UnitPrice;

                    // Kiểm tra xem đã có lô tương ứng trong kho chưa
                    var cleanBatchNo = item.BatchNumber.Trim().ToUpper();
                    var existingBatch = await _context.MedicineBatches.FirstOrDefaultAsync(b =>
                        b.MedicineId == item.MedicineId &&
                        b.BatchNumber == cleanBatchNo);

                    Guid batchId;

                    if (existingBatch != null)
                    {
                        // Cộng dồn tồn kho vào lô hiện có
                        existingBatch.InitialQuantity += quantityInBaseUnit;
                        existingBatch.RemainingQuantity += quantityInBaseUnit;
                        existingBatch.PurchasePrice = baseUnitPrice;
                        existingBatch.Status = "ACTIVE";
                        existingBatch.MfgDate = item.MfgDate;
                        existingBatch.ExpDate = item.ExpDate;

                        _unitOfWork.Repository<MedicineBatch>().Update(existingBatch);
                        batchId = existingBatch.Id;
                    }
                    else
                    {
                        // Tạo lô mới
                        var newBatch = new MedicineBatch
                        {
                            MedicineId = item.MedicineId,
                            BatchNumber = cleanBatchNo,
                            MfgDate = item.MfgDate,
                            ExpDate = item.ExpDate,
                            InitialQuantity = quantityInBaseUnit,
                            RemainingQuantity = quantityInBaseUnit,
                            PurchasePrice = baseUnitPrice,
                            Status = "ACTIVE"
                        };

                        await _unitOfWork.Repository<MedicineBatch>().AddAsync(newBatch);
                        await _unitOfWork.CommitAsync();
                        batchId = newBatch.Id;
                    }

                    // Cập nhật giá vốn trong MedicineUnit nếu có giá nhập mới
                    if (item.UnitPrice > 0)
                    {
                        unit.CostPrice = item.UnitPrice;
                        _unitOfWork.Repository<MedicineUnit>().Update(unit);
                    }

                    // Tạo ReceiptDetail
                    var detail = new ReceiptDetail
                    {
                        ReceiptId = receipt.Id,
                        MedicineId = item.MedicineId,
                        BatchId = batchId,
                        UnitId = item.UnitId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        LineTotal = item.Quantity * item.UnitPrice
                    };

                    await _unitOfWork.Repository<ReceiptDetail>().AddAsync(detail);
                }

                // Ghi AuditLog
                await LogAuditAsync("warehouse_receipts", receipt.Id.ToString(), "CREATE", null, SerializeEntity(receipt));

                await _unitOfWork.CommitTransactionAsync();

                TempData["SuccessMessage"] = $"Tạo phiếu nhập kho '{receipt.ReceiptCode}' thành công! Đã cập nhật tồn kho và mở bán lại cho các bánh vừa nhập.";
                return RedirectToAction(nameof(ReceiptDetails), new { id = receipt.Id });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi lưu phiếu nhập: " + ex.Message);
                await PopulateCreateReceiptViewDataAsync(model, model.PreselectedMedicineId);
                return View(model);
            }
        }

        // =========================================================================
        // 5.1 NHẬP NHANH BÁNH TỰ LÀM VỪA NƯỚNG XONG: POST /Warehouse/CreateInHouseBakeReceipt
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("WAREHOUSE.IMPORT")]
        public async Task<IActionResult> CreateInHouseBakeReceipt(InHouseBakeCreateDto model)
        {
            var selectedItems = (model.Items ?? new List<InHouseBakeItemDto>())
                .Where(x => x.MedicineId != Guid.Empty && x.BakedQuantity > 0)
                .ToList();

            if (model.SingleMedicineId.HasValue && model.SingleMedicineId.Value != Guid.Empty)
            {
                selectedItems = selectedItems
                    .Where(x => x.MedicineId == model.SingleMedicineId.Value)
                    .ToList();
            }

            if (selectedItems.Count == 0)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập số lượng bánh vừa nướng xong (> 0) cho ít nhất 1 loại bánh Hương Cake tự làm.";
                return RedirectToAction(nameof(CreateReceipt), new { medicineId = model.SingleMedicineId });
            }

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdStr, out var creatorId))
            {
                var adminUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
                creatorId = adminUser?.Id ?? Guid.Empty;
            }

            var bakerName = string.IsNullOrWhiteSpace(model.BakerName)
                ? GetCurrentUserDisplayName()
                : model.BakerName.Trim();

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                var todayPrefix = $"NB-{DateTime.Today:yyyyMMdd}-";
                var seq = await _context.WarehouseReceipts.CountAsync(r => r.ReceiptCode.StartsWith(todayPrefix)) + 1;
                string receiptCode;
                do
                {
                    receiptCode = $"{todayPrefix}{seq:D3}";
                    seq++;
                } while (await _context.WarehouseReceipts.AnyAsync(r => r.ReceiptCode == receiptCode));

                var receipt = new WarehouseReceipt
                {
                    ReceiptCode = receiptCode,
                    ReceiptType = "IN_HOUSE_BAKE",
                    SupplierId = null,
                    CreatedBy = creatorId,
                    ReceiptDate = DateTimeOffset.UtcNow,
                    TotalAmount = 0m,
                    Note = string.IsNullOrWhiteSpace(model.Note)
                        ? "Nhập nhanh bánh Hương Cake tự làm vừa nướng xong"
                        : model.Note.Trim(),
                    Status = "COMPLETED",
                    ImporterName = bakerName,
                    ImporterSignature = string.IsNullOrWhiteSpace(model.BakerSignature) ? null : model.BakerSignature.Trim()
                };

                await _unitOfWork.Repository<WarehouseReceipt>().AddAsync(receipt);
                await _unitOfWork.CommitAsync();

                decimal totalAmount = 0m;
                decimal totalBakedCount = 0m;
                var mfgDate = DateTime.Today;

                foreach (var item in selectedItems)
                {
                    var unit = await _context.MedicineUnits
                        .FirstOrDefaultAsync(u => u.Id == item.BaseUnitId && u.MedicineId == item.MedicineId)
                        ?? await _context.MedicineUnits.FirstOrDefaultAsync(u => u.MedicineId == item.MedicineId && u.IsBaseUnit)
                        ?? await _context.MedicineUnits.FirstOrDefaultAsync(u => u.MedicineId == item.MedicineId);

                    if (unit == null)
                    {
                        throw new Exception($"Không tìm thấy đơn vị tính cho bánh {item.Name}.");
                    }

                    var conv = unit.ConversionRate > 0 ? unit.ConversionRate : 1m;
                    var qtyInBase = item.BakedQuantity * conv;
                    var unitPrice = unit.CostPrice;
                    var baseUnitPrice = conv > 0 ? unitPrice / conv : unitPrice;
                    var expDate = item.ExpDate.Date > mfgDate ? item.ExpDate.Date : mfgDate.AddDays(3);

                    var batchPrefix = $"BAKE-{DateTime.Today:yyyyMMdd}-";
                    var batchSeq = await _context.MedicineBatches.CountAsync(b => b.MedicineId == item.MedicineId && b.BatchNumber.StartsWith(batchPrefix)) + 1;
                    string batchNumber;
                    do
                    {
                        batchNumber = $"{batchPrefix}{batchSeq:D2}";
                        batchSeq++;
                    } while (await _context.MedicineBatches.AnyAsync(b => b.MedicineId == item.MedicineId && b.BatchNumber == batchNumber));

                    var newBatch = new MedicineBatch
                    {
                        MedicineId = item.MedicineId,
                        BatchNumber = batchNumber,
                        MfgDate = mfgDate,
                        ExpDate = expDate,
                        InitialQuantity = qtyInBase,
                        RemainingQuantity = qtyInBase,
                        PurchasePrice = baseUnitPrice,
                        Status = "ACTIVE"
                    };

                    await _unitOfWork.Repository<MedicineBatch>().AddAsync(newBatch);
                    await _unitOfWork.CommitAsync();

                    var lineTotal = item.BakedQuantity * unitPrice;
                    totalAmount += lineTotal;
                    totalBakedCount += item.BakedQuantity;

                    var detail = new ReceiptDetail
                    {
                        ReceiptId = receipt.Id,
                        MedicineId = item.MedicineId,
                        BatchId = newBatch.Id,
                        UnitId = unit.Id,
                        Quantity = item.BakedQuantity,
                        UnitPrice = unitPrice,
                        LineTotal = lineTotal
                    };

                    await _unitOfWork.Repository<ReceiptDetail>().AddAsync(detail);
                }

                receipt.TotalAmount = totalAmount;
                _unitOfWork.Repository<WarehouseReceipt>().Update(receipt);

                await LogAuditAsync("warehouse_receipts", receipt.Id.ToString(), "CREATE_IN_HOUSE_BAKE", null, SerializeEntity(receipt));
                await _unitOfWork.CommitTransactionAsync();

                TempData["SuccessMessage"] = $"Đã nhập kho thành công {totalBakedCount:N0} sản phẩm bánh Hương Cake vừa nướng xong (Phiếu {receipt.ReceiptCode}). Bánh đã sẵn sàng mở bán!";
                return RedirectToAction(nameof(ReceiptDetails), new { id = receipt.Id });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                TempData["ErrorMessage"] = "Lỗi khi nhập kho bánh vừa nướng xong: " + ex.Message;
                return RedirectToAction(nameof(CreateReceipt), new { medicineId = model.SingleMedicineId });
            }
        }

        // =========================================================================
        // 6. XEM CHI TIẾT & IN PHIẾU: GET /Warehouse/ReceiptDetails/{id}
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.VIEW")]
        public async Task<IActionResult> ReceiptDetails(Guid id)
        {
            var receipt = await _context.WarehouseReceipts
                .Include(r => r.Supplier)
                .Include(r => r.Creator)
                .Include(r => r.Details)
                    .ThenInclude(d => d.Medicine)
                .Include(r => r.Details)
                    .ThenInclude(d => d.Unit)
                .Include(r => r.Details)
                    .ThenInclude(d => d.Batch)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);

            if (receipt == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiếu nhập kho yêu cầu.";
                return RedirectToAction(nameof(Receipts));
            }

            var model = new WarehouseReceiptDetailDto
            {
                Id = receipt.Id,
                ReceiptCode = receipt.ReceiptCode,
                ReceiptType = receipt.ReceiptType,
                ReceiptDate = receipt.ReceiptDate,
                SupplierName = receipt.ReceiptType == "IN_HOUSE_BAKE"
                    ? "Bếp Bánh Tươi Hương Cake (Tự làm)"
                    : (receipt.Supplier?.Name ?? "Nhà cung cấp vãng lai"),
                SupplierPhone = receipt.Supplier?.Phone,
                SupplierAddress = receipt.Supplier?.Address,
                SupplierTaxCode = receipt.Supplier?.TaxCode,
                CreatorName = receipt.Creator.FullName ?? receipt.Creator.Username,
                ImporterName = receipt.ImporterName ?? (receipt.Creator.FullName ?? receipt.Creator.Username),
                ImporterSignature = receipt.ImporterSignature,
                TotalAmount = receipt.TotalAmount,
                Status = receipt.Status,
                Note = receipt.Note,
                CreatedAt = receipt.CreatedAt,
                Details = receipt.Details.Select(d => new ReceiptDetailItemDto
                {
                    Id = d.Id,
                    MedicineCode = d.Medicine.Code,
                    MedicineName = d.Medicine.Name,
                    UnitName = d.Unit.UnitName,
                    ConversionRate = d.Unit.ConversionRate,
                    BatchNumber = d.Batch.BatchNumber,
                    MfgDate = d.Batch.MfgDate,
                    ExpDate = d.Batch.ExpDate,
                    Quantity = d.Quantity,
                    UnitPrice = d.UnitPrice,
                    LineTotal = d.LineTotal
                }).ToList()
            };

            return View(model);
        }

        // =========================================================================
        // 7. AJAX API: Lấy danh sách đơn vị tính theo MedicineId
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.IMPORT")]
        public async Task<IActionResult> GetMedicineUnits(Guid medicineId)
        {
            var units = await _context.MedicineUnits
                .Where(u => u.MedicineId == medicineId)
                .OrderByDescending(u => u.IsBaseUnit)
                .Select(u => new MedicineUnitOptionDto
                {
                    UnitId = u.Id,
                    UnitName = u.UnitName,
                    ConversionRate = u.ConversionRate,
                    CostPrice = u.CostPrice,
                    SalePrice = u.SalePrice,
                    IsBaseUnit = u.IsBaseUnit
                })
                .ToListAsync();

            return Json(units);
        }

        // =========================================================================
        // 8. AJAX API: Tìm kiếm thuốc cho form autocomplete
        // =========================================================================
        [HttpGet]
        [HasPermission("WAREHOUSE.IMPORT")]
        public async Task<IActionResult> SearchMedicines(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return Json(new List<object>());
            }

            var query = term.Trim().ToLower();
            var medicines = await _context.Medicines
                .Include(m => m.Units)
                .Where(m => m.IsActive && (m.Code.ToLower().Contains(query) || m.Name.ToLower().Contains(query)))
                .Take(15)
                .Select(m => new
                {
                    id = m.Id,
                    code = m.Code,
                    name = m.Name,
                    baseUnit = m.Units.Where(u => u.IsBaseUnit).Select(u => u.UnitName).FirstOrDefault() ?? "Viên"
                })
                .ToListAsync();

            return Json(medicines);
        }

        private static bool IsInHouseCake(string? manufacturer)
        {
            if (string.IsNullOrWhiteSpace(manufacturer)) return true;
            return manufacturer.Contains("Hương Cake", StringComparison.OrdinalIgnoreCase)
                || manufacturer.Contains("Huong Cake", StringComparison.OrdinalIgnoreCase)
                || manufacturer.Contains("Bếp Bánh", StringComparison.OrdinalIgnoreCase)
                || manufacturer.Contains("Tự làm", StringComparison.OrdinalIgnoreCase);
        }

        private string GetCurrentUserDisplayName()
        {
            var fullName = User.FindFirst("FullName")?.Value;
            if (!string.IsNullOrWhiteSpace(fullName)) return fullName.Trim();
            return User.Identity?.Name ?? "Nhân viên kho";
        }

        private async Task PopulateCreateReceiptViewDataAsync(WarehouseReceiptCreateDto model, Guid? medicineId)
        {
            model.AvailableSuppliers = await _context.Suppliers
                .Where(s => s.IsActive)
                .OrderBy(s => s.Name)
                .Select(s => new SupplierOptionDto { Id = s.Id, SupplierCode = s.SupplierCode, Name = s.Name })
                .ToListAsync();

            var nowUtc = DateTime.UtcNow;
            var medicines = await _context.Medicines
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .Where(m => m.IsActive)
                .AsNoTracking()
                .OrderBy(m => m.Name)
                .ToListAsync();

            if (medicineId.HasValue && medicineId.Value != Guid.Empty)
            {
                var target = medicines.FirstOrDefault(m => m.Id == medicineId.Value);
                if (target != null)
                {
                    var units = target.Units
                        .OrderByDescending(u => u.IsBaseUnit)
                        .Select(u => new MedicineUnitOptionDto
                        {
                            UnitId = u.Id,
                            UnitName = u.UnitName,
                            ConversionRate = u.ConversionRate,
                            CostPrice = u.CostPrice,
                            SalePrice = u.SalePrice,
                            IsBaseUnit = u.IsBaseUnit
                        })
                        .ToList();

                    var baseUnit = target.Units.FirstOrDefault(u => u.IsBaseUnit) ?? target.Units.FirstOrDefault();
                    var currentStock = target.Batches
                        .Where(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > nowUtc)
                        .Sum(b => b.RemainingQuantity);

                    model.PreselectedMedicineId = target.Id;
                    model.PreselectedMedicine = new PreselectedMedicineDto
                    {
                        MedicineId = target.Id,
                        Code = target.Code,
                        Name = target.Name,
                        CategoryName = target.Category?.Name ?? string.Empty,
                        Manufacturer = target.Manufacturer,
                        IsInHouseBaked = IsInHouseCake(target.Manufacturer),
                        CurrentStock = currentStock,
                        BaseUnitId = baseUnit?.Id ?? Guid.Empty,
                        BaseUnitName = baseUnit?.UnitName ?? "Cái",
                        DefaultCostPrice = (baseUnit != null && baseUnit.CostPrice > 0) ? baseUnit.CostPrice : 0m,
                        Units = units
                    };
                }
            }

            model.InHouseCakes = medicines
                .Where(m => IsInHouseCake(m.Manufacturer) && m.Units.Any())
                .Select(m =>
                {
                    var baseUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.First();
                    var avail = m.Batches
                        .Where(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > nowUtc)
                        .Sum(b => b.RemainingQuantity);

                    return new InHouseBakeItemDto
                    {
                        MedicineId = m.Id,
                        Code = m.Code,
                        Name = m.Name,
                        CategoryName = m.Category?.Name ?? string.Empty,
                        BaseUnitId = baseUnit.Id,
                        BaseUnitName = baseUnit.UnitName,
                        CurrentStock = avail,
                        IsPreselected = medicineId.HasValue && m.Id == medicineId.Value,
                        BakedQuantity = 0m,
                        ExpDate = DateTime.Today.AddDays(3)
                    };
                })
                .OrderByDescending(c => c.IsPreselected)
                .ThenBy(c => c.CurrentStock <= 0 ? 0 : (c.CurrentStock <= 50 ? 1 : 2))
                .ThenBy(c => c.Name)
                .ToList();

            if (string.IsNullOrWhiteSpace(model.ImporterName))
            {
                model.ImporterName = GetCurrentUserDisplayName();
            }
        }

        // =========================================================================
        // Helper: Ghi AuditLog
        // =========================================================================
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
