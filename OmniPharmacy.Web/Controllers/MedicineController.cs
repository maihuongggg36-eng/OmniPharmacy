using System;
using System.Collections.Generic;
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
    [OmniPharmacy.Web.Authorization.HasPermission("MEDICINE:VIEW")]
    public class MedicineController : Controller
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles,
            WriteIndented = false
        };

        private static string SerializeEntity(object? obj)
        {
            if (obj == null) return "{}";
            try
            {
                return JsonSerializer.Serialize(obj, _jsonOptions);
            }
            catch
            {
                return "{}";
            }
        }

        private readonly IUnitOfWork _unitOfWork;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public MedicineController(IUnitOfWork unitOfWork, ApplicationDbContext context, IWebHostEnvironment webHostEnvironment)
        {
            _unitOfWork = unitOfWork;
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        private async Task<string?> SaveUploadedImageAsync(IFormFile? file, string code)
        {
            if (file == null || file.Length == 0) return null;

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".svg", ".gif", ".bmp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext))
            {
                return null;
            }
            if (ext == ".jfif") ext = ".jpg";

            var webRoot = _webHostEnvironment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsFolder = Path.Combine(webRoot, "images", "medicines");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var safeCode = new string(code.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray()).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(safeCode)) safeCode = "med";
            var fileName = $"{safeCode}_{Guid.NewGuid().ToString("N")[..8]}{ext}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return "/images/medicines/" + fileName;
        }

        private async Task<string?> SaveCroppedImageDataAsync(string? dataUrl, string code)
        {
            if (string.IsNullOrWhiteSpace(dataUrl)) return null;
            const string prefix = "data:image/";
            if (!dataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;

            var commaIdx = dataUrl.IndexOf(',');
            if (commaIdx <= prefix.Length) return null;

            var header = dataUrl.Substring(prefix.Length, commaIdx - prefix.Length).ToLowerInvariant();
            if (!header.Contains(";base64")) return null;

            var format = header.Split(';')[0].Trim();
            var ext = format switch
            {
                "jpeg" or "jpg" => ".jpg",
                "png" => ".png",
                "webp" => ".webp",
                _ => string.Empty
            };
            if (string.IsNullOrEmpty(ext)) return null;

            try
            {
                var base64Data = dataUrl[(commaIdx + 1)..];
                var bytes = Convert.FromBase64String(base64Data);
                if (bytes.Length == 0 || bytes.Length > 8 * 1024 * 1024) return null;

                var webRoot = _webHostEnvironment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var uploadsFolder = Path.Combine(webRoot, "images", "medicines");
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                var safeCode = new string(code.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray()).ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(safeCode)) safeCode = "med";
                var fileName = $"{safeCode}_{Guid.NewGuid().ToString("N")[..8]}{ext}";
                var filePath = Path.Combine(uploadsFolder, fileName);

                await System.IO.File.WriteAllBytesAsync(filePath, bytes);
                return "/images/medicines/" + fileName;
            }
            catch
            {
                return null;
            }
        }

        // =========================================================================
        // 1. GET: /Medicine/Index (Danh sách thuốc, phân trang & tìm kiếm)
        // =========================================================================
        [HttpGet]
        [HasPermission("MEDICINE.VIEW")]
        public async Task<IActionResult> Index(string? searchTerm, Guid? categoryId, string? statusFilter, int page = 1, int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 10;

            var query = _context.Medicines
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .AsNoTracking()
                .AsQueryable();

            // 1. Tìm kiếm theo tên, mã hoặc hoạt chất
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(m =>
                    m.Code.ToLower().Contains(term) ||
                    m.Name.ToLower().Contains(term) ||
                    m.ActiveIngredient.ToLower().Contains(term) ||
                    m.RegistrationNo.ToLower().Contains(term));
            }

            // 2. Lọc theo danh mục
            if (categoryId.HasValue && categoryId.Value != Guid.Empty)
            {
                query = query.Where(m => m.CategoryId == categoryId.Value);
            }

            // 3. Lọc theo trạng thái
            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                switch (statusFilter.ToUpper())
                {
                    case "ACTIVE":
                        query = query.Where(m => m.IsActive);
                        break;
                    case "INACTIVE":
                        query = query.Where(m => !m.IsActive);
                        break;
                    case "PRESCRIPTION":
                        query = query.Where(m => m.IsPrescription);
                        break;
                }
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(m => m.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new MedicineListItemDto
                {
                    Id = m.Id,
                    Code = m.Code,
                    Name = m.Name,
                    RegistrationNo = m.RegistrationNo,
                    CategoryName = m.Category.Name,
                    ActiveIngredient = m.ActiveIngredient,
                    Manufacturer = m.Manufacturer,
                    IsPrescription = m.IsPrescription,
                    IsActive = m.IsActive,
                    ImageUrl = m.ImageUrl ?? "/images/medicines/medicine-default.svg",
                    TotalStockQuantity = m.Batches.Where(b => b.Status == "ACTIVE").Sum(b => b.RemainingQuantity),
                    BaseUnitName = m.Units.Where(u => u.IsBaseUnit).Select(u => u.UnitName).FirstOrDefault() ?? "Cái",
                    BaseUnitSalePrice = m.Units.Where(u => u.IsBaseUnit).Select(u => u.SalePrice).FirstOrDefault(),
                    UnitsSummary = m.Units.Select(u => u.UnitName).ToList()
                })
                .ToListAsync();

            var categories = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOptionDto { Id = c.Id, Name = c.Name })
                .ToListAsync();

            var viewModel = new MedicineListViewModel
            {
                Items = items,
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                CategoryId = categoryId,
                StatusFilter = statusFilter,
                Categories = categories
            };

            return View(viewModel);
        }

        // =========================================================================
        // 2. GET: /Medicine/Details/{id} (Chi tiết thuốc, đơn vị & tồn kho lô)
        // =========================================================================
        [HttpGet]
        [HasPermission("MEDICINE.VIEW")]
        public async Task<IActionResult> Details(Guid id)
        {
            var med = await _context.Medicines
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id);

            if (med == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin món bánh yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            var baseUnit = med.Units.FirstOrDefault(u => u.IsBaseUnit);

            var model = new MedicineDetailDto
            {
                Id = med.Id,
                Code = med.Code,
                Name = med.Name,
                RegistrationNo = med.RegistrationNo,
                CategoryName = med.Category.Name,
                ActiveIngredient = med.ActiveIngredient,
                DosageForm = med.DosageForm,
                PackagingSpec = med.PackagingSpec,
                Manufacturer = med.Manufacturer,
                OriginCountry = med.OriginCountry,
                IsPrescription = med.IsPrescription,
                IsActive = med.IsActive,
                ImageUrl = med.ImageUrl ?? "/images/medicines/medicine-default.svg",
                CreatedAt = med.CreatedAt,
                UpdatedAt = med.UpdatedAt,
                TotalStockQuantity = med.Batches.Where(b => b.Status == "ACTIVE").Sum(b => b.RemainingQuantity),
                BaseUnitName = baseUnit?.UnitName ?? "Đơn vị cơ sở",
                Units = med.Units
                    .OrderByDescending(u => u.IsBaseUnit)
                    .ThenBy(u => u.ConversionRate)
                    .Select(u => new MedicineUnitDto
                {
                    Id = u.Id,
                    MedicineId = u.MedicineId,
                    UnitName = u.UnitName,
                    ConversionRate = u.ConversionRate,
                    Barcode = u.Barcode,
                    IsBaseUnit = u.IsBaseUnit,
                    CostPrice = u.CostPrice,
                    SalePrice = u.SalePrice
                }).ToList(),
                Batches = med.Batches.OrderBy(b => b.ExpDate).Select(b => new MedicineBatchDetailDto
                {
                    Id = b.Id,
                    BatchNumber = b.BatchNumber,
                    MfgDate = b.MfgDate,
                    ExpDate = b.ExpDate,
                    InitialQuantity = b.InitialQuantity,
                    RemainingQuantity = b.RemainingQuantity,
                    PurchasePrice = b.PurchasePrice,
                    Status = b.Status
                }).ToList()
            };

            return View(model);
        }

        // =========================================================================
        // 3. GET: /Medicine/Create
        // =========================================================================
        [HttpGet]
        [HasPermission("MEDICINE.CREATE")]
        public async Task<IActionResult> Create()
        {
            var model = new MedicineCreateUpdateDto
            {
                AvailableCategories = await GetCategoryOptionsAsync(),
                Units = new List<MedicineUnitDto>
                {
                    new MedicineUnitDto
                    {
                        UnitName = "Cái",
                        ConversionRate = 1.0000m,
                        IsBaseUnit = true,
                        CostPrice = 20000m,
                        SalePrice = 35000m
                    }
                }
            };

            return View(model);
        }

        // =========================================================================
        // 4. POST: /Medicine/Create
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.CREATE")]
        [RequestSizeLimit(15 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 15 * 1024 * 1024, ValueLengthLimit = 15 * 1024 * 1024)]
        public async Task<IActionResult> Create(MedicineCreateUpdateDto model, IFormFile? imageFile, string? croppedImageData = null)
        {
            // Kiểm tra trùng mã bánh
            if (await _context.Medicines.AnyAsync(m => m.Code.ToLower() == model.Code.Trim().ToLower()))
            {
                ModelState.AddModelError("Code", "Mã bánh này đã tồn tại trong hệ thống.");
            }

            // Kiểm tra trùng số đăng ký kiểm định
            if (await _context.Medicines.AnyAsync(m => m.RegistrationNo.ToLower() == model.RegistrationNo.Trim().ToLower()))
            {
                ModelState.AddModelError("RegistrationNo", "Mã kiểm định chất lượng này đã tồn tại.");
            }

            // Kiểm tra ít nhất 1 đơn vị tính & phải có đơn vị cơ sở
            model.Units ??= new List<MedicineUnitDto>();
            if (model.Units.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Sản phẩm bánh phải có ít nhất một đơn vị bán ra.");
            }
            else
            {
                var baseCount = model.Units.Count(u => u.IsBaseUnit);
                if (baseCount != 1)
                {
                    ModelState.AddModelError(string.Empty, "Phải chọn duy nhất một đơn vị bán ra làm đơn vị cơ sở.");
                }

                var dupName = model.Units
                    .Where(u => !string.IsNullOrWhiteSpace(u.UnitName))
                    .GroupBy(u => u.UnitName.Trim().ToLower())
                    .FirstOrDefault(g => g.Count() > 1);
                if (dupName != null)
                {
                    ModelState.AddModelError(string.Empty, $"Tên đơn vị '{dupName.First().UnitName.Trim()}' bị trùng lặp.");
                }

                var barcodesInModel = model.Units
                    .Where(u => !string.IsNullOrWhiteSpace(u.Barcode))
                    .Select(u => u.Barcode!.Trim())
                    .ToList();

                var dupBarcode = barcodesInModel
                    .GroupBy(b => b.ToLower())
                    .FirstOrDefault(g => g.Count() > 1);
                if (dupBarcode != null)
                {
                    ModelState.AddModelError(string.Empty, $"Mã vạch '{dupBarcode.First()}' bị trùng lặp trong cùng sản phẩm.");
                }

                foreach (var bc in barcodesInModel.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (await _context.MedicineUnits.AnyAsync(u => u.Barcode != null && u.Barcode.ToLower() == bc.ToLower()))
                    {
                        ModelState.AddModelError(string.Empty, $"Mã vạch '{bc}' đã tồn tại ở sản phẩm bánh khác.");
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                model.AvailableCategories = await GetCategoryOptionsAsync();
                return View(model);
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                var croppedImage = await SaveCroppedImageDataAsync(croppedImageData, model.Code);
                var uploadedImage = !string.IsNullOrWhiteSpace(croppedImage)
                    ? croppedImage
                    : await SaveUploadedImageAsync(imageFile, model.Code);
                var finalImageUrl = !string.IsNullOrWhiteSpace(uploadedImage) 
                    ? uploadedImage 
                    : (!string.IsNullOrWhiteSpace(model.ImageUrl) ? model.ImageUrl.Trim() : "/images/medicines/medicine-default.svg");

                var medicine = new Medicine
                {
                    CategoryId = model.CategoryId,
                    Code = model.Code.Trim().ToUpper(),
                    Name = model.Name.Trim(),
                    RegistrationNo = model.RegistrationNo.Trim().ToUpper(),
                    ActiveIngredient = model.ActiveIngredient.Trim(),
                    DosageForm = model.DosageForm?.Trim(),
                    PackagingSpec = model.PackagingSpec?.Trim(),
                    Manufacturer = model.Manufacturer.Trim(),
                    OriginCountry = model.OriginCountry.Trim(),
                    IsPrescription = model.IsPrescription,
                    ImageUrl = finalImageUrl,
                    IsActive = model.IsActive
                };

                await _unitOfWork.Repository<Medicine>().AddAsync(medicine);
                await _unitOfWork.CommitAsync();

                // Lưu các đơn vị tính
                foreach (var unitDto in model.Units!)
                {
                    var unit = new MedicineUnit
                    {
                        MedicineId = medicine.Id,
                        UnitName = unitDto.UnitName.Trim(),
                        ConversionRate = unitDto.IsBaseUnit ? 1.0000m : unitDto.ConversionRate,
                        Barcode = string.IsNullOrWhiteSpace(unitDto.Barcode) ? null : unitDto.Barcode.Trim(),
                        IsBaseUnit = unitDto.IsBaseUnit,
                        CostPrice = unitDto.CostPrice,
                        SalePrice = unitDto.SalePrice
                    };
                    await _unitOfWork.Repository<MedicineUnit>().AddAsync(unit);
                }

                // Tạo lô bánh khởi tạo để sản phẩm mới có thể đặt mua ngay ngoài storefront
                var baseUnitDto = model.Units!.FirstOrDefault(u => u.IsBaseUnit) ?? model.Units!.First();
                var initBatch = new MedicineBatch
                {
                    MedicineId = medicine.Id,
                    BatchNumber = $"LOT-{medicine.Code}-{DateTime.UtcNow:yyMMdd}",
                    MfgDate = DateTime.UtcNow.Date,
                    ExpDate = DateTime.UtcNow.Date.AddDays(30),
                    InitialQuantity = 100m,
                    RemainingQuantity = 100m,
                    ReservedQuantity = 0m,
                    PurchasePrice = baseUnitDto.CostPrice,
                    Status = "ACTIVE"
                };
                await _unitOfWork.Repository<MedicineBatch>().AddAsync(initBatch);

                // Ghi AuditLog
                await LogAuditAsync("medicines", medicine.Id.ToString(), "CREATE", null, SerializeEntity(medicine));

                await _unitOfWork.CommitTransactionAsync();

                TempData["SuccessMessage"] = $"Thêm mới món bánh '{medicine.Name}' ({medicine.Code}) thành công!";
                return RedirectToAction(nameof(Details), new { id = medicine.Id });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi lưu món bánh: " + ex.Message);
                model.AvailableCategories = await GetCategoryOptionsAsync();
                return View(model);
            }
        }

        // =========================================================================
        // 5. GET: /Medicine/Edit/{id}
        // =========================================================================
        [HttpGet]
        [HasPermission("MEDICINE.UPDATE")]
        public async Task<IActionResult> Edit(Guid id)
        {
            var med = await _context.Medicines
                .Include(m => m.Units)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (med == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin món bánh cần chỉnh sửa.";
                return RedirectToAction(nameof(Index));
            }

            var model = new MedicineCreateUpdateDto
            {
                Id = med.Id,
                CategoryId = med.CategoryId,
                Code = med.Code,
                Name = med.Name,
                RegistrationNo = med.RegistrationNo,
                ActiveIngredient = med.ActiveIngredient,
                DosageForm = med.DosageForm,
                PackagingSpec = med.PackagingSpec,
                Manufacturer = med.Manufacturer,
                OriginCountry = med.OriginCountry,
                IsPrescription = med.IsPrescription,
                IsActive = med.IsActive,
                ImageUrl = med.ImageUrl,
                AvailableCategories = await GetCategoryOptionsAsync(),
                Units = med.Units
                    .OrderByDescending(u => u.IsBaseUnit)
                    .ThenBy(u => u.ConversionRate)
                    .Select(u => new MedicineUnitDto
                {
                    Id = u.Id,
                    MedicineId = u.MedicineId,
                    UnitName = u.UnitName,
                    ConversionRate = u.ConversionRate,
                    Barcode = u.Barcode,
                    IsBaseUnit = u.IsBaseUnit,
                    CostPrice = u.CostPrice,
                    SalePrice = u.SalePrice
                }).ToList()
            };

            ViewBag.LockedUnitIds = await GetLockedUnitIdsAsync(id);
            return View(model);
        }

        // =========================================================================
        // 5B. AJAX: POST /Medicine/UpdateImage/{id} (Lưu ngay hình ảnh minh họa)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.UPDATE")]
        [RequestSizeLimit(15 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 15 * 1024 * 1024, ValueLengthLimit = 15 * 1024 * 1024)]
        public async Task<IActionResult> UpdateImage(Guid id, IFormFile? imageFile, string? imageUrl, bool removeImage = false, string? croppedImageData = null)
        {
            var medicine = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == id);
            if (medicine == null)
            {
                return Json(new { success = false, message = "Không tìm thấy sản phẩm bánh cần cập nhật ảnh." });
            }

            string? newImageUrl = null;
            if (removeImage)
            {
                newImageUrl = "/images/medicines/medicine-default.svg";
            }
            else
            {
                var cropped = await SaveCroppedImageDataAsync(croppedImageData, medicine.Code);
                if (!string.IsNullOrWhiteSpace(cropped))
                {
                    newImageUrl = cropped;
                }
                else if (imageFile != null && imageFile.Length > 0)
                {
                    var uploaded = await SaveUploadedImageAsync(imageFile, medicine.Code);
                    if (string.IsNullOrWhiteSpace(uploaded))
                    {
                        return Json(new { success = false, message = "Định dạng ảnh không được hỗ trợ. Vui lòng chọn file PNG, JPG, JPEG, WEBP hoặc SVG." });
                    }
                    newImageUrl = uploaded;
                }
                else if (!string.IsNullOrWhiteSpace(imageUrl))
                {
                    var trimmed = imageUrl.Trim();
                    if (trimmed.Length > 500)
                    {
                        return Json(new { success = false, message = "Đường dẫn URL ảnh quá dài (tối đa 500 ký tự). Hãy tải trực tiếp file ảnh từ máy tính." });
                    }
                    newImageUrl = trimmed;
                }
                else
                {
                    return Json(new { success = false, message = "Chưa có ảnh mới hoặc thay đổi khung ảnh nào để lưu." });
                }
            }

            var oldImageUrl = medicine.ImageUrl;
            medicine.ImageUrl = newImageUrl;
            medicine.UpdatedAt = DateTimeOffset.UtcNow;

            await LogAuditAsync("medicines", medicine.Id.ToString(), "UPDATE_IMAGE",
                SerializeEntity(new { ImageUrl = oldImageUrl }),
                SerializeEntity(new { ImageUrl = medicine.ImageUrl }));
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                imageUrl = medicine.ImageUrl,
                message = removeImage ? "Đã đưa ảnh bánh về mặc định!" : "Đã lưu hình ảnh minh họa mới thành công!"
            });
        }

        // =========================================================================
        // 6. POST: /Medicine/Edit/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.UPDATE")]
        [RequestSizeLimit(15 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 15 * 1024 * 1024, ValueLengthLimit = 15 * 1024 * 1024)]
        public async Task<IActionResult> Edit(Guid id, MedicineCreateUpdateDto model, IFormFile? imageFile, bool removeImage = false, string? croppedImageData = null)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            // Nếu đã có file tải lên / ảnh cắt từ khung / thao tác xóa ảnh thì bỏ qua lỗi validation trên URL cũ
            if (!string.IsNullOrWhiteSpace(croppedImageData) || (imageFile != null && imageFile.Length > 0) || removeImage)
            {
                ModelState.Remove(nameof(model.ImageUrl));
                ModelState.Remove("ImageUrl");
            }

            // Kiểm tra trùng mã bánh với món bánh khác
            if (await _context.Medicines.AnyAsync(m => m.Id != id && m.Code.ToLower() == model.Code.Trim().ToLower()))
            {
                ModelState.AddModelError("Code", "Mã bánh này đã trùng với một món bánh khác.");
            }

            // Kiểm tra trùng số đăng ký kiểm định với món bánh khác
            if (await _context.Medicines.AnyAsync(m => m.Id != id && m.RegistrationNo.ToLower() == model.RegistrationNo.Trim().ToLower()))
            {
                ModelState.AddModelError("RegistrationNo", "Mã kiểm định chất lượng này đã trùng với một món bánh khác.");
            }

            // Kiểm tra danh sách đơn vị bán ra & giá tiền
            model.Units ??= new List<MedicineUnitDto>();
            if (model.Units.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Sản phẩm bánh phải có ít nhất một đơn vị bán ra.");
            }
            else
            {
                var baseCount = model.Units.Count(u => u.IsBaseUnit);
                if (baseCount != 1)
                {
                    ModelState.AddModelError(string.Empty, "Phải chọn duy nhất một đơn vị bán ra làm đơn vị cơ sở.");
                }

                var dupUnitName = model.Units
                    .Where(u => !string.IsNullOrWhiteSpace(u.UnitName))
                    .GroupBy(u => u.UnitName.Trim().ToLower())
                    .FirstOrDefault(g => g.Count() > 1);
                if (dupUnitName != null)
                {
                    ModelState.AddModelError(string.Empty, $"Tên đơn vị '{dupUnitName.First().UnitName.Trim()}' bị trùng lặp.");
                }

                var barcodesInModel = model.Units
                    .Where(u => !string.IsNullOrWhiteSpace(u.Barcode))
                    .Select(u => u.Barcode!.Trim())
                    .ToList();

                var dupBarcode = barcodesInModel
                    .GroupBy(b => b.ToLower())
                    .FirstOrDefault(g => g.Count() > 1);
                if (dupBarcode != null)
                {
                    ModelState.AddModelError(string.Empty, $"Mã vạch '{dupBarcode.First()}' bị trùng lặp giữa các đơn vị.");
                }

                foreach (var bc in barcodesInModel.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (await _context.MedicineUnits.AnyAsync(u => u.MedicineId != id && u.Barcode != null && u.Barcode.ToLower() == bc.ToLower()))
                    {
                        ModelState.AddModelError(string.Empty, $"Mã vạch '{bc}' đã được dùng cho món bánh khác.");
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                model.AvailableCategories = await GetCategoryOptionsAsync();
                ViewBag.LockedUnitIds = await GetLockedUnitIdsAsync(id);
                return View(model);
            }

            var medicine = await _context.Medicines
                .Include(m => m.Units)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (medicine == null)
            {
                TempData["ErrorMessage"] = "Món bánh không tồn tại hoặc đã bị xóa.";
                return RedirectToAction(nameof(Index));
            }

            var lockedUnitIds = await GetLockedUnitIdsAsync(id);
            var existingUnits = medicine.Units.ToList();
            var incomingIds = model.Units
                .Where(u => u.Id.HasValue && u.Id.Value != Guid.Empty)
                .Select(u => u.Id!.Value)
                .ToHashSet();

            var unitsToDelete = existingUnits.Where(u => !incomingIds.Contains(u.Id)).ToList();

            var oldValues = SerializeEntity(medicine);
            string? persistedNewImagePath = null;

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                medicine.CategoryId = model.CategoryId;
                medicine.Code = model.Code.Trim().ToUpper();
                medicine.Name = model.Name.Trim();
                medicine.RegistrationNo = model.RegistrationNo.Trim().ToUpper();
                medicine.ActiveIngredient = model.ActiveIngredient.Trim();
                medicine.DosageForm = model.DosageForm?.Trim();
                medicine.PackagingSpec = model.PackagingSpec?.Trim();
                medicine.Manufacturer = model.Manufacturer.Trim();
                medicine.OriginCountry = model.OriginCountry.Trim();
                medicine.IsPrescription = model.IsPrescription;
                medicine.IsActive = model.IsActive;
                medicine.UpdatedAt = DateTimeOffset.UtcNow;

                var croppedImage = removeImage ? null : await SaveCroppedImageDataAsync(croppedImageData, model.Code);
                var uploadedImage = !string.IsNullOrWhiteSpace(croppedImage)
                    ? croppedImage
                    : await SaveUploadedImageAsync(imageFile, model.Code);
                if (!string.IsNullOrWhiteSpace(uploadedImage))
                {
                    medicine.ImageUrl = uploadedImage;
                    persistedNewImagePath = uploadedImage;
                }
                else if (removeImage || string.IsNullOrWhiteSpace(model.ImageUrl))
                {
                    medicine.ImageUrl = "/images/medicines/medicine-default.svg";
                }
                else
                {
                    medicine.ImageUrl = model.ImageUrl.Trim();
                }

                _unitOfWork.Repository<Medicine>().Update(medicine);

                // Đồng bộ đơn vị bán ra & giá tiền theo 3 pha an toàn:
                // Pha 1: Giải phóng tên & mã vạch của các đơn vị sắp xóa để tránh xung đột unique index
                if (unitsToDelete.Count > 0)
                {
                    foreach (var unitToRemove in unitsToDelete)
                    {
                        unitToRemove.UnitName = $"__DEL_{unitToRemove.Id:N}";
                        unitToRemove.Barcode = null;
                        unitToRemove.IsBaseUnit = false;
                        _unitOfWork.Repository<MedicineUnit>().Update(unitToRemove);
                    }
                    await _unitOfWork.CommitAsync();
                }

                // Pha 2: Cập nhật các đơn vị giữ lại (xử lý an toàn nếu đổi chéo tên giữa 2 đơn vị trong cùng 1 lần lưu) & thêm đơn vị mới
                var retainedUnitUpdates = model.Units
                    .Where(u => u.Id.HasValue && u.Id.Value != Guid.Empty)
                    .Select(u => new { Dto = u, Entity = existingUnits.FirstOrDefault(eu => eu.Id == u.Id!.Value) })
                    .Where(x => x.Entity != null)
                    .ToList();

                var retainedNamesSet = retainedUnitUpdates
                    .Select(x => x.Entity!.UnitName.Trim())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                bool hasCrossNameSwap = retainedUnitUpdates.Any(x =>
                    !string.Equals(x.Entity!.UnitName.Trim(), x.Dto.UnitName.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    retainedNamesSet.Contains(x.Dto.UnitName.Trim()));

                if (hasCrossNameSwap)
                {
                    foreach (var x in retainedUnitUpdates)
                    {
                        x.Entity!.UnitName = $"__TMP_{x.Entity.Id:N}";
                    }
                    await _unitOfWork.CommitAsync();
                }

                var remainingUnitCandidates = new List<MedicineUnit>();

                foreach (var x in retainedUnitUpdates)
                {
                    var existingUnit = x.Entity!;
                    var unitDto = x.Dto;
                    var oldUnitValues = SerializeEntity(existingUnit);
                    existingUnit.UnitName = unitDto.UnitName.Trim();
                    existingUnit.IsBaseUnit = unitDto.IsBaseUnit;
                    existingUnit.ConversionRate = unitDto.IsBaseUnit ? 1.0000m : unitDto.ConversionRate;
                    existingUnit.CostPrice = unitDto.CostPrice;
                    existingUnit.SalePrice = unitDto.SalePrice;
                    existingUnit.Barcode = string.IsNullOrWhiteSpace(unitDto.Barcode) ? null : unitDto.Barcode.Trim();

                    _unitOfWork.Repository<MedicineUnit>().Update(existingUnit);
                    await LogAuditAsync("medicine_units", existingUnit.Id.ToString(), "UPDATE", oldUnitValues, SerializeEntity(existingUnit));
                    remainingUnitCandidates.Add(existingUnit);
                }

                foreach (var unitDto in model.Units.Where(u => !u.Id.HasValue || u.Id.Value == Guid.Empty || existingUnits.All(eu => eu.Id != u.Id.Value)))
                {
                    var newUnit = new MedicineUnit
                    {
                        MedicineId = medicine.Id,
                        UnitName = unitDto.UnitName.Trim(),
                        IsBaseUnit = unitDto.IsBaseUnit,
                        ConversionRate = unitDto.IsBaseUnit ? 1.0000m : unitDto.ConversionRate,
                        CostPrice = unitDto.CostPrice,
                        SalePrice = unitDto.SalePrice,
                        Barcode = string.IsNullOrWhiteSpace(unitDto.Barcode) ? null : unitDto.Barcode.Trim()
                    };

                    await _unitOfWork.Repository<MedicineUnit>().AddAsync(newUnit);
                    await LogAuditAsync("medicine_units", newUnit.Id.ToString(), "CREATE", null, SerializeEntity(newUnit));
                    remainingUnitCandidates.Add(newUnit);
                }

                await _unitOfWork.CommitAsync();

                // Pha 3: Chuyển liên kết lịch sử (đơn hàng, phiếu nhập, đơn đặt mẫu) của đơn vị bị xóa sang đơn vị cơ sở còn lại rồi xóa hẳn
                if (unitsToDelete.Count > 0)
                {
                    var fallbackUnit = remainingUnitCandidates.FirstOrDefault(u => u.IsBaseUnit) ?? remainingUnitCandidates.FirstOrDefault();
                    if (fallbackUnit == null)
                    {
                        throw new InvalidOperationException("Sản phẩm bánh phải còn ít nhất một đơn vị bán ra.");
                    }

                    var deleteIds = unitsToDelete.Select(u => u.Id).ToHashSet();

                    var refOrderItems = await _context.OrderItems.Where(x => deleteIds.Contains(x.UnitId)).ToListAsync();
                    foreach (var oi in refOrderItems) oi.UnitId = fallbackUnit.Id;

                    var refReceiptDetails = await _context.ReceiptDetails.Where(x => deleteIds.Contains(x.UnitId)).ToListAsync();
                    foreach (var rd in refReceiptDetails) rd.UnitId = fallbackUnit.Id;

                    var refPrescriptionItems = await _context.PrescriptionItems.Where(x => deleteIds.Contains(x.UnitId)).ToListAsync();
                    foreach (var pi in refPrescriptionItems) pi.UnitId = fallbackUnit.Id;

                    var cartItems = await _context.CartItems.Where(ci => deleteIds.Contains(ci.UnitId)).ToListAsync();
                    if (cartItems.Count > 0)
                    {
                        _context.CartItems.RemoveRange(cartItems);
                    }

                    await _unitOfWork.CommitAsync();

                    foreach (var unitToRemove in unitsToDelete)
                    {
                        _unitOfWork.Repository<MedicineUnit>().Delete(unitToRemove);
                        await LogAuditAsync("medicine_units", unitToRemove.Id.ToString(), "DELETE", SerializeEntity(unitToRemove), null);
                    }
                }

                // Ghi AuditLog cho sản phẩm bánh
                await LogAuditAsync("medicines", medicine.Id.ToString(), "UPDATE", oldValues, SerializeEntity(medicine));

                await _unitOfWork.CommitTransactionAsync();

                TempData["SuccessMessage"] = $"Cập nhật thông tin, hình ảnh, giá tiền và đơn vị bán ra của bánh '{medicine.Name}' thành công!";
                return RedirectToAction(nameof(Details), new { id = medicine.Id });
            }
            catch (DbUpdateConcurrencyException)
            {
                await _unitOfWork.RollbackTransactionAsync();
                if (!string.IsNullOrWhiteSpace(persistedNewImagePath)) model.ImageUrl = persistedNewImagePath;
                ModelState.AddModelError(string.Empty, "Dữ liệu đã bị thay đổi bởi người dùng khác. Vui lòng tải lại trang.");
                model.AvailableCategories = await GetCategoryOptionsAsync();
                ViewBag.LockedUnitIds = lockedUnitIds;
                return View(model);
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                if (!string.IsNullOrWhiteSpace(persistedNewImagePath)) model.ImageUrl = persistedNewImagePath;
                ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi cập nhật: " + ex.Message);
                model.AvailableCategories = await GetCategoryOptionsAsync();
                ViewBag.LockedUnitIds = lockedUnitIds;
                return View(model);
            }
        }

        // =========================================================================
        // 7. POST: /Medicine/Delete/{id} (Soft Delete bằng IsActive)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.DELETE")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var medicine = await _unitOfWork.Repository<Medicine>().GetByIdAsync(id);
            if (medicine == null)
            {
                return Json(new { success = false, message = "Không tìm thấy món bánh cần xóa." });
            }

            var oldStatus = medicine.IsActive;
            medicine.IsActive = false; // Soft delete
            _unitOfWork.Repository<Medicine>().Update(medicine);

            await LogAuditAsync("medicines", medicine.Id.ToString(), "DELETE", 
                SerializeEntity(new { IsActive = oldStatus }), 
                SerializeEntity(new { IsActive = false }));

            await _unitOfWork.CommitAsync();

            return Json(new { success = true, message = $"Đã ngừng kinh doanh món bánh '{medicine.Name}' ({medicine.Code})." });
        }

        // =========================================================================
        // 8. AJAX: /Medicine/AddUnit (Thêm đơn vị tính inline)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.UPDATE")]
        public async Task<IActionResult> AddUnit([FromBody] MedicineUnitDto dto)
        {
            if (dto.MedicineId == null || dto.MedicineId == Guid.Empty)
            {
                return Json(new { success = false, message = "Mã món bánh không hợp lệ." });
            }

            if (string.IsNullOrWhiteSpace(dto.UnitName))
            {
                return Json(new { success = false, message = "Tên đơn vị không được để trống." });
            }

            if (dto.ConversionRate <= 0)
            {
                return Json(new { success = false, message = "Hệ số quy đổi phải lớn hơn 0." });
            }

            if (dto.CostPrice < 0 || dto.SalePrice < 0)
            {
                return Json(new { success = false, message = "Giá nhập và giá bán lẻ không được nhỏ hơn 0." });
            }

            // Kiểm tra trùng tên đơn vị tính của bánh
            var exists = await _context.MedicineUnits.AnyAsync(u =>
                u.MedicineId == dto.MedicineId &&
                u.UnitName.ToLower() == dto.UnitName.Trim().ToLower());

            if (exists)
            {
                return Json(new { success = false, message = $"Đơn vị '{dto.UnitName}' đã tồn tại cho món bánh này." });
            }

            var cleanBarcode = string.IsNullOrWhiteSpace(dto.Barcode) ? null : dto.Barcode.Trim();
            if (cleanBarcode != null)
            {
                var barcodeExists = await _context.MedicineUnits.AnyAsync(u =>
                    u.Barcode != null && u.Barcode.ToLower() == cleanBarcode.ToLower());
                if (barcodeExists)
                {
                    return Json(new { success = false, message = $"Mã vạch '{cleanBarcode}' đã được gán cho đơn vị khác." });
                }
            }

            // Nếu đơn vị mới là BaseUnit, hủy BaseUnit của các đơn vị cũ
            if (dto.IsBaseUnit)
            {
                var existingBaseUnits = await _context.MedicineUnits
                    .Where(u => u.MedicineId == dto.MedicineId && u.IsBaseUnit)
                    .ToListAsync();

                foreach (var bu in existingBaseUnits)
                {
                    bu.IsBaseUnit = false;
                    _unitOfWork.Repository<MedicineUnit>().Update(bu);
                }
            }

            var newUnit = new MedicineUnit
            {
                MedicineId = dto.MedicineId.Value,
                UnitName = dto.UnitName.Trim(),
                ConversionRate = dto.IsBaseUnit ? 1.0000m : dto.ConversionRate,
                Barcode = cleanBarcode,
                IsBaseUnit = dto.IsBaseUnit,
                CostPrice = dto.CostPrice,
                SalePrice = dto.SalePrice
            };

            await _unitOfWork.Repository<MedicineUnit>().AddAsync(newUnit);
            var parentMedAdd = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == newUnit.MedicineId);
            if (parentMedAdd != null) parentMedAdd.UpdatedAt = DateTimeOffset.UtcNow;
            await LogAuditAsync("medicine_units", newUnit.Id.ToString(), "CREATE", null, SerializeEntity(newUnit));
            await _unitOfWork.CommitAsync();

            return Json(new
            {
                success = true,
                message = $"Đã thêm đơn vị tính '{newUnit.UnitName}' thành công!",
                unit = new
                {
                    id = newUnit.Id,
                    unitName = newUnit.UnitName,
                    conversionRate = newUnit.ConversionRate,
                    barcode = newUnit.Barcode ?? "",
                    isBaseUnit = newUnit.IsBaseUnit,
                    costPrice = newUnit.CostPrice,
                    salePrice = newUnit.SalePrice
                }
            });
        }

        // =========================================================================
        // 8B. AJAX: /Medicine/UpdateUnit (Chỉnh sửa đơn vị bán ra & giá tiền)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.UPDATE")]
        public async Task<IActionResult> UpdateUnit([FromBody] MedicineUnitDto dto)
        {
            if (dto.Id == null || dto.Id == Guid.Empty)
            {
                return Json(new { success = false, message = "Mã đơn vị cần cập nhật không hợp lệ." });
            }

            var unit = await _context.MedicineUnits.FirstOrDefaultAsync(u => u.Id == dto.Id.Value);
            if (unit == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn vị tính cần chỉnh sửa." });
            }

            if (string.IsNullOrWhiteSpace(dto.UnitName))
            {
                return Json(new { success = false, message = "Tên đơn vị không được để trống." });
            }

            if (!dto.IsBaseUnit && dto.ConversionRate <= 0)
            {
                return Json(new { success = false, message = "Hệ số quy đổi phải lớn hơn 0." });
            }

            if (dto.CostPrice < 0 || dto.SalePrice < 0)
            {
                return Json(new { success = false, message = "Giá nhập và giá bán lẻ không được nhỏ hơn 0." });
            }

            var cleanName = dto.UnitName.Trim();
            var duplicateName = await _context.MedicineUnits.AnyAsync(u =>
                u.MedicineId == unit.MedicineId &&
                u.Id != unit.Id &&
                u.UnitName.ToLower() == cleanName.ToLower());

            if (duplicateName)
            {
                return Json(new { success = false, message = $"Đơn vị '{cleanName}' đã tồn tại cho món bánh này." });
            }

            var cleanBarcode = string.IsNullOrWhiteSpace(dto.Barcode) ? null : dto.Barcode.Trim();
            if (cleanBarcode != null)
            {
                var duplicateBarcode = await _context.MedicineUnits.AnyAsync(u =>
                    u.Id != unit.Id &&
                    u.Barcode != null &&
                    u.Barcode.ToLower() == cleanBarcode.ToLower());
                if (duplicateBarcode)
                {
                    return Json(new { success = false, message = $"Mã vạch '{cleanBarcode}' đã được sử dụng cho đơn vị khác." });
                }
            }

            if (unit.IsBaseUnit && !dto.IsBaseUnit)
            {
                var hasOtherBase = await _context.MedicineUnits.AnyAsync(u =>
                    u.MedicineId == unit.MedicineId &&
                    u.Id != unit.Id &&
                    u.IsBaseUnit);
                if (!hasOtherBase)
                {
                    return Json(new
                    {
                        success = false,
                        message = "Phải có ít nhất một đơn vị cơ sở. Hãy chọn đơn vị khác làm cơ sở thay thế trước."
                    });
                }
            }

            var oldValues = SerializeEntity(unit);

            if (dto.IsBaseUnit && !unit.IsBaseUnit)
            {
                var otherBaseUnits = await _context.MedicineUnits
                    .Where(u => u.MedicineId == unit.MedicineId && u.Id != unit.Id && u.IsBaseUnit)
                    .ToListAsync();

                foreach (var bu in otherBaseUnits)
                {
                    bu.IsBaseUnit = false;
                    _unitOfWork.Repository<MedicineUnit>().Update(bu);
                }
            }

            unit.UnitName = cleanName;
            unit.IsBaseUnit = dto.IsBaseUnit;
            unit.ConversionRate = dto.IsBaseUnit ? 1.0000m : dto.ConversionRate;
            unit.CostPrice = dto.CostPrice;
            unit.SalePrice = dto.SalePrice;
            unit.Barcode = cleanBarcode;

            _unitOfWork.Repository<MedicineUnit>().Update(unit);
            var parentMedUpd = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == unit.MedicineId);
            if (parentMedUpd != null) parentMedUpd.UpdatedAt = DateTimeOffset.UtcNow;
            await LogAuditAsync("medicine_units", unit.Id.ToString(), "UPDATE", oldValues, SerializeEntity(unit));
            await _unitOfWork.CommitAsync();

            return Json(new
            {
                success = true,
                message = $"Đã cập nhật đơn vị '{unit.UnitName}' và giá bán thành công!",
                unit = new
                {
                    id = unit.Id,
                    unitName = unit.UnitName,
                    conversionRate = unit.ConversionRate,
                    barcode = unit.Barcode ?? "",
                    isBaseUnit = unit.IsBaseUnit,
                    costPrice = unit.CostPrice,
                    salePrice = unit.SalePrice
                }
            });
        }

        // =========================================================================
        // 9. AJAX: /Medicine/DeleteUnit/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("MEDICINE.UPDATE")]
        public async Task<IActionResult> DeleteUnit(Guid id)
        {
            var unit = await _context.MedicineUnits.FirstOrDefaultAsync(u => u.Id == id);
            if (unit == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn vị tính." });
            }

            // Kiểm tra nếu là BaseUnit và còn đơn vị khác
            var totalUnits = await _context.MedicineUnits.CountAsync(u => u.MedicineId == unit.MedicineId);
            if (totalUnits <= 1)
            {
                return Json(new { success = false, message = "Sản phẩm bánh phải có ít nhất một đơn vị tính, không thể xóa." });
            }

            if (unit.IsBaseUnit)
            {
                return Json(new { success = false, message = "Không thể xóa đơn vị cơ sở. Vui lòng thiết lập đơn vị khác làm cơ sở trước." });
            }

            var fallbackUnit = await _context.MedicineUnits
                .Where(u => u.MedicineId == unit.MedicineId && u.Id != unit.Id)
                .OrderByDescending(u => u.IsBaseUnit)
                .ThenBy(u => u.ConversionRate)
                .FirstOrDefaultAsync();

            if (fallbackUnit == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn vị thay thế để bảo toàn dữ liệu." });
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                var refOrderItems = await _context.OrderItems.Where(x => x.UnitId == unit.Id).ToListAsync();
                foreach (var oi in refOrderItems) oi.UnitId = fallbackUnit.Id;

                var refReceiptDetails = await _context.ReceiptDetails.Where(x => x.UnitId == unit.Id).ToListAsync();
                foreach (var rd in refReceiptDetails) rd.UnitId = fallbackUnit.Id;

                var refPrescriptionItems = await _context.PrescriptionItems.Where(x => x.UnitId == unit.Id).ToListAsync();
                foreach (var pi in refPrescriptionItems) pi.UnitId = fallbackUnit.Id;

                var cartItems = await _context.CartItems.Where(ci => ci.UnitId == unit.Id).ToListAsync();
                if (cartItems.Count > 0)
                {
                    _context.CartItems.RemoveRange(cartItems);
                }

                await _unitOfWork.CommitAsync();

                _unitOfWork.Repository<MedicineUnit>().Delete(unit);
                var parentMedDel = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == unit.MedicineId);
                if (parentMedDel != null) parentMedDel.UpdatedAt = DateTimeOffset.UtcNow;
                await LogAuditAsync("medicine_units", unit.Id.ToString(), "DELETE", SerializeEntity(unit), null);
                await _unitOfWork.CommitTransactionAsync();

                return Json(new { success = true, message = $"Đã xóa đơn vị '{unit.UnitName}' thành công." });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                return Json(new { success = false, message = "Không thể xóa đơn vị: " + ex.Message });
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
            catch
            {
                // Không gián đoạn luồng chính nếu ghi audit log có lỗi
            }
        }

        private async Task<HashSet<Guid>> GetLockedUnitIdsAsync(Guid medicineId)
        {
            var unitIds = await _context.MedicineUnits
                .Where(u => u.MedicineId == medicineId)
                .Select(u => u.Id)
                .ToListAsync();

            if (unitIds.Count == 0) return new HashSet<Guid>();

            var usedInOrders = await _context.OrderItems
                .Where(x => unitIds.Contains(x.UnitId))
                .Select(x => x.UnitId)
                .ToListAsync();

            var usedInReceipts = await _context.ReceiptDetails
                .Where(x => unitIds.Contains(x.UnitId))
                .Select(x => x.UnitId)
                .ToListAsync();

            var usedInPrescriptions = await _context.PrescriptionItems
                .Where(x => unitIds.Contains(x.UnitId))
                .Select(x => x.UnitId)
                .ToListAsync();

            return usedInOrders
                .Concat(usedInReceipts)
                .Concat(usedInPrescriptions)
                .ToHashSet();
        }

        private async Task<List<CategoryOptionDto>> GetCategoryOptionsAsync()
        {
            return await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOptionDto { Id = c.Id, Name = c.Name })
                .ToListAsync();
        }
    }
}
