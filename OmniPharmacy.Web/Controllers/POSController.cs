using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Domain.Interfaces;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [OmniPharmacy.Web.Authorization.HasPermission("ORDER.CREATE")]
    public class POSController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<POSController> _logger;

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            WriteIndented = false
        };

        public POSController(
            ApplicationDbContext context,
            IUnitOfWork unitOfWork,
            ILogger<POSController> logger)
        {
            _context = context;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        // =========================================================================
        // 1. MÀN HÌNH BÁN HÀNG POS: GET /POS hoặc /POS/Index
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewBag.CurrentUserName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Thu ngân Hương Cake";
            ViewBag.UserRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "PHARMACIST";

            // Lấy danh mục thuốc để lọc nhanh trên thanh danh mục
            var categories = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.Slug == "thuc-pham-chuc-nang" ? 0 : 1)
                .ThenBy(c => c.Name)
                .Select(c => new { 
                    c.Id, 
                    c.Name, 
                    c.Slug,
                    c.DiscountPercent,
                    MedicineCount = c.Medicines.Count(m => m.IsActive)
                })
                .ToListAsync();

            ViewBag.Categories = categories;

            return View();
        }

        // =========================================================================
        // 2. TÌM KIẾM THUỐC (AJAX): GET /POS/SearchMedicine?q=xxx&categoryId=xxx
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> SearchMedicine(string? q, Guid? categoryId)
        {
            try
            {
                var query = _context.Medicines
                    .Include(m => m.Category)
                    .Include(m => m.Units)
                    .Include(m => m.Batches)
                    .Where(m => m.IsActive)
                    .AsNoTracking()
                    .AsQueryable();

                if (categoryId.HasValue && categoryId.Value != Guid.Empty)
                {
                    query = query.Where(m => m.CategoryId == categoryId.Value);
                }
                else if (!string.IsNullOrWhiteSpace(q))
                {
                    var term = q.Trim().ToLower();
                    query = query.Where(m =>
                        m.Code.ToLower().Contains(term) ||
                        m.Name.ToLower().Contains(term) ||
                        (m.Category != null && m.Category.Name.ToLower().Contains(term)) ||
                        m.Units.Any(u => u.Barcode != null && u.Barcode.ToLower().Contains(term)) ||
                        (m.ActiveIngredient != null && m.ActiveIngredient.ToLower().Contains(term)));
                }

                var now = DateTime.UtcNow;

                var medicines = await query
                    .OrderBy(m => m.Name)
                    .Take(50)
                    .ToListAsync();

                var results = medicines.Select(m =>
                {
                    var discPercent = m.Category?.DiscountPercent ?? 0;

                    // Lọc các lô còn hạn và còn tồn kho theo FEFO
                    var activeBatches = m.Batches
                        .Where(b => b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > now)
                        .OrderBy(b => b.ExpDate)
                        .Select(b => new PosBatchDto
                        {
                            BatchId = b.Id,
                            BatchNumber = b.BatchNumber,
                            ExpDate = b.ExpDate,
                            RemainingQuantity = b.RemainingQuantity,
                            DaysUntilExpiry = (b.ExpDate - now).Days
                        })
                        .ToList();

                    var totalAvailableQty = activeBatches.Sum(b => b.RemainingQuantity);
                    var baseUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
                    var barcode = m.Units.FirstOrDefault(u => !string.IsNullOrEmpty(u.Barcode))?.Barcode;

                    var unitsDto = m.Units.OrderBy(u => u.ConversionRate).Select(u =>
                    {
                        var origPrice = u.SalePrice;
                        var discountedPrice = discPercent > 0
                            ? Math.Round(origPrice * (100 - discPercent) / 100m)
                            : origPrice;

                        return new PosMedicineUnitDto
                        {
                            UnitId = u.Id,
                            UnitName = u.UnitName,
                            ConversionRate = u.ConversionRate,
                            OriginalPrice = origPrice,
                            Price = discountedPrice,
                            DiscountedPrice = discountedPrice,
                            DiscountPercent = discPercent,
                            IsBaseUnit = u.IsBaseUnit
                        };
                    }).ToList();

                    var defaultOrigPrice = baseUnit?.SalePrice ?? 0;
                    var defaultDiscountedPrice = discPercent > 0
                        ? Math.Round(defaultOrigPrice * (100 - discPercent) / 100m)
                        : defaultOrigPrice;

                    return new PosMedicineSearchResultDto
                    {
                        MedicineId = m.Id,
                        Code = m.Code,
                        Name = m.Name,
                        Barcode = barcode,
                        CategoryId = m.CategoryId,
                        CategoryName = m.Category?.Name ?? "Chưa phân loại",
                        DiscountPercent = discPercent,
                        ActiveIngredient = m.ActiveIngredient,
                        IsPrescription = m.IsPrescription,
                        ImageUrl = !string.IsNullOrWhiteSpace(m.ImageUrl) ? m.ImageUrl : "/images/medicines/medicine-default.svg",
                        BaseUnitName = baseUnit?.UnitName ?? "Viên",
                        TotalAvailableQuantity = totalAvailableQty,
                        OriginalPrice = defaultOrigPrice,
                        DefaultPrice = defaultDiscountedPrice,
                        Units = unitsDto,
                        AvailableBatches = activeBatches
                    };
                }).ToList();

                return Json(results);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tìm kiếm thuốc POS");
                return StatusCode(500, new { message = "Lỗi máy chủ khi tìm kiếm thuốc." });
            }
        }

        // =========================================================================
        // 2.1. LẤY THUỐC THEO DANH MỤC: GET /POS/GetMedicinesByCategory?categoryId=xxx&slug=xxx
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> GetMedicinesByCategory(Guid? categoryId, string? slug)
        {
            if (!categoryId.HasValue && !string.IsNullOrWhiteSpace(slug))
            {
                var cat = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == slug);
                categoryId = cat?.Id;
            }

            return await SearchMedicine(null, categoryId);
        }

        // =========================================================================
        // 3. LẤY DANH SÁCH ĐƠN VỊ TÍNH (AJAX): GET /POS/GetMedicineUnits/{medicineId}
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> GetMedicineUnits(Guid? medicineId, [FromRoute] Guid? id)
        {
            var targetId = medicineId ?? id;
            if (!targetId.HasValue || targetId.Value == Guid.Empty)
            {
                return BadRequest(new { message = "Thiếu mã thuốc." });
            }

            var units = await _context.MedicineUnits
                .Where(u => u.MedicineId == targetId.Value)
                .OrderBy(u => u.ConversionRate)
                .Select(u => new PosMedicineUnitDto
                {
                    UnitId = u.Id,
                    UnitName = u.UnitName,
                    ConversionRate = u.ConversionRate,
                    Price = u.SalePrice,
                    IsBaseUnit = u.IsBaseUnit
                })
                .ToListAsync();

            return Json(units);
        }

        // =========================================================================
        // 4. LẤY CÁC LÔ CÒN HÀNG FEFO (AJAX): GET /POS/GetAvailableBatches/{medicineId}
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> GetAvailableBatches(Guid? medicineId, [FromRoute] Guid? id)
        {
            var targetId = medicineId ?? id;
            if (!targetId.HasValue || targetId.Value == Guid.Empty)
            {
                return BadRequest(new { message = "Thiếu mã thuốc." });
            }

            var now = DateTime.UtcNow;

            var batches = await _context.MedicineBatches
                .Where(b => b.MedicineId == targetId.Value && b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > now)
                .OrderBy(b => b.ExpDate) // FEFO
                .Select(b => new PosBatchDto
                {
                    BatchId = b.Id,
                    BatchNumber = b.BatchNumber,
                    ExpDate = b.ExpDate,
                    RemainingQuantity = b.RemainingQuantity,
                    DaysUntilExpiry = (b.ExpDate - now).Days
                })
                .ToListAsync();

            return Json(batches);
        }

        // =========================================================================
        // 5. TẠO ĐƠN HÀNG MỚI (AJAX POST): POST /POS/CreateOrder
        // =========================================================================
        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequestDto request)
        {
            if (request == null || request.Items == null || !request.Items.Any())
            {
                return BadRequest(new CreateOrderResponseDto
                {
                    Success = false,
                    Message = "Đơn hàng phải có ít nhất 1 sản phẩm."
                });
            }

            foreach (var item in request.Items)
            {
                if (item.Quantity <= 0)
                {
                    return BadRequest(new CreateOrderResponseDto
                    {
                        Success = false,
                        Message = "Số lượng sản phẩm bán phải lớn hơn 0."
                    });
                }
                if (item.UnitPrice < 0)
                {
                    return BadRequest(new CreateOrderResponseDto
                    {
                        Success = false,
                        Message = "Đơn giá không được âm."
                    });
                }
            }

            // Lấy ID người tạo đơn từ User Claims
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdStr, out var creatorId))
            {
                var adminUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
                creatorId = adminUser?.Id ?? Guid.Empty;
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                // 1. Tự sinh mã đơn hàng: DH-YYYYMMDD-XXX (vd: DH-20261002-001)
                var todayPrefix = $"DH-{DateTime.Today:yyyyMMdd}-";
                var countToday = await _context.Orders
                    .CountAsync(o => o.OrderCode.StartsWith(todayPrefix));
                var orderCode = $"{todayPrefix}{(countToday + 1):D3}";

                // 2. Tìm hoặc liên kết khách hàng nếu có SĐT
                Guid? customerId = request.CustomerId;
                string? customerInfoNote = null;

                if (!string.IsNullOrWhiteSpace(request.CustomerPhone))
                {
                    var cleanPhone = request.CustomerPhone.Trim();
                    var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.PhoneNumber == cleanPhone);
                    if (existingUser != null)
                    {
                        customerId = existingUser.Id;
                    }
                    else if (!string.IsNullOrWhiteSpace(request.CustomerName))
                    {
                        customerInfoNote = $"[Khách hàng: {request.CustomerName.Trim()} - SĐT: {cleanPhone}]";
                    }
                }
                else if (!string.IsNullOrWhiteSpace(request.CustomerName))
                {
                    customerInfoNote = $"[Khách hàng: {request.CustomerName.Trim()}]";
                }

                var fullNote = string.Join(" | ", new[] { customerInfoNote, request.Note?.Trim() }.Where(s => !string.IsNullOrEmpty(s)));

                var order = new Order
                {
                    OrderCode = orderCode,
                    Channel = "POS",
                    CustomerId = customerId,
                    CreatorId = creatorId,
                    OrderDate = DateTimeOffset.UtcNow,
                    TotalMerchandiseAmount = 0,
                    DiscountAmount = Math.Max(0, request.DiscountAmount),
                    ShippingFee = Math.Max(0, request.ShippingFee),
                    FinalAmount = 0,
                    PaymentStatus = "PAID",
                    OrderStatus = "COMPLETED",
                    ShippingAddress = request.CustomerAddress?.Trim(),
                    Note = string.IsNullOrWhiteSpace(fullNote) ? null : fullNote
                };

                await _unitOfWork.Repository<Order>().AddAsync(order);
                await _unitOfWork.CommitAsync();

                decimal totalMerchandiseAmount = 0;
                var now = DateTime.UtcNow;

                // 3. Xử lý trừ kho theo FEFO và tạo OrderItem
                foreach (var itemReq in request.Items)
                {
                    var medicine = await _context.Medicines
                        .Include(m => m.Units)
                        .FirstOrDefaultAsync(m => m.Id == itemReq.MedicineId);

                    if (medicine == null)
                    {
                        throw new InvalidOperationException($"Không tìm thấy sản phẩm bánh có ID: {itemReq.MedicineId}");
                    }

                    var unit = medicine.Units.FirstOrDefault(u => u.Id == itemReq.UnitId);
                    if (unit == null)
                    {
                        throw new InvalidOperationException($"Không tìm thấy đơn vị tính {itemReq.UnitId} cho bánh {medicine.Name}");
                    }

                    // Quy đổi số lượng bán sang đơn vị cơ sở
                    var conversionRate = unit.ConversionRate > 0 ? unit.ConversionRate : 1;
                    var requiredBaseQty = itemReq.Quantity * conversionRate;

                    // Lấy các lô còn hàng sắp xếp theo FEFO (ExpDate ASC)
                    var availableBatches = await _context.MedicineBatches
                        .Where(b => b.MedicineId == itemReq.MedicineId && b.Status == "ACTIVE" && b.RemainingQuantity > 0 && b.ExpDate > now)
                        .OrderBy(b => b.ExpDate)
                        .ToListAsync();

                    // Nếu người dùng chọn lô cụ thể thì ưu tiên lô đó lên trước
                    if (itemReq.BatchId.HasValue && itemReq.BatchId.Value != Guid.Empty)
                    {
                        var selectedBatch = availableBatches.FirstOrDefault(b => b.Id == itemReq.BatchId.Value);
                        if (selectedBatch != null)
                        {
                            availableBatches.Remove(selectedBatch);
                            availableBatches.Insert(0, selectedBatch);
                        }
                    }

                    var totalAvail = availableBatches.Sum(b => b.RemainingQuantity);
                    if (totalAvail < requiredBaseQty)
                    {
                        var baseUnitName = medicine.Units.FirstOrDefault(u => u.IsBaseUnit)?.UnitName ?? "đơn vị cơ sở";
                        throw new InvalidOperationException($"Bánh '{medicine.Name}' không đủ tồn kho khả dụng! Cần {itemReq.Quantity} {unit.UnitName} ({requiredBaseQty:N0} {baseUnitName}), nhưng tồn kho chỉ còn {totalAvail:N0} {baseUnitName}.");
                    }

                    // Khấu trừ theo FEFO và tạo các OrderItem
                    var remainingToDeduct = requiredBaseQty;
                    foreach (var batch in availableBatches)
                    {
                        if (remainingToDeduct <= 0) break;

                        var deductFromThisBatch = Math.Min(batch.RemainingQuantity, remainingToDeduct);
                        batch.RemainingQuantity -= deductFromThisBatch;
                        if (batch.RemainingQuantity <= 0)
                        {
                            batch.RemainingQuantity = 0;
                            batch.Status = "EMPTY";
                        }

                        // Quy đổi số lượng trừ từ batch này ra đơn vị bán của dòng
                        var itemQtyInSelectedUnit = deductFromThisBatch / conversionRate;
                        var originalUnitPrice = itemReq.OriginalUnitPrice > 0 
                            ? itemReq.OriginalUnitPrice 
                            : (itemReq.UnitPrice + (itemReq.Quantity > 0 ? (itemReq.DiscountAmount / itemReq.Quantity) : 0));
                        var itemDiscount = itemReq.Quantity > 0 ? (itemReq.DiscountAmount * (itemQtyInSelectedUnit / itemReq.Quantity)) : 0;
                        var lineTotal = Math.Max(0, (itemQtyInSelectedUnit * originalUnitPrice) - itemDiscount);

                        var orderItem = new OrderItem
                        {
                            OrderId = order.Id,
                            MedicineId = medicine.Id,
                            BatchId = batch.Id,
                            UnitId = unit.Id,
                            Quantity = itemQtyInSelectedUnit,
                            UnitPrice = originalUnitPrice,
                            DiscountAmount = itemDiscount,
                            LineTotal = lineTotal
                        };

                        await _unitOfWork.Repository<OrderItem>().AddAsync(orderItem);

                        totalMerchandiseAmount += (itemQtyInSelectedUnit * originalUnitPrice);
                        remainingToDeduct -= deductFromThisBatch;
                    }
                }

                // 4. Cập nhật số tiền đơn hàng
                order.TotalMerchandiseAmount = totalMerchandiseAmount;
                var effectiveDiscount = request.DiscountAmount > 0 
                    ? request.DiscountAmount 
                    : request.Items.Sum(i => i.DiscountAmount);
                order.DiscountAmount = effectiveDiscount;
                var finalAmount = Math.Max(0, totalMerchandiseAmount - effectiveDiscount + order.ShippingFee);
                order.FinalAmount = finalAmount;

                // 5. Tạo giao dịch thanh toán
                var paymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "CASH" : request.PaymentMethod.Trim().ToUpper();
                var transaction = new PaymentTransaction
                {
                    OrderId = order.Id,
                    PaymentMethod = paymentMethod,
                    Amount = finalAmount,
                    TransactionTime = DateTimeOffset.UtcNow,
                    Status = "SUCCESS"
                };

                await _unitOfWork.Repository<PaymentTransaction>().AddAsync(transaction);

                // 6. Ghi AuditLog
                var auditLog = new AuditLog
                {
                    TableName = "orders",
                    RecordId = order.Id.ToString(),
                    Action = "CREATE_POS_ORDER",
                    ChangedBy = creatorId,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = JsonSerializer.Serialize(new
                    {
                        order.OrderCode,
                        order.Channel,
                        order.FinalAmount,
                        PaymentMethod = paymentMethod,
                        ItemCount = request.Items.Count
                    }, _jsonOptions),
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                };

                await _unitOfWork.Repository<AuditLog>().AddAsync(auditLog);

                // 7. Commit toàn bộ thay đổi
                await _unitOfWork.CommitAsync();
                await _unitOfWork.CommitTransactionAsync();

                decimal changeAmount = 0;
                if (request.AmountPaid > finalAmount)
                {
                    changeAmount = request.AmountPaid - finalAmount;
                }

                _logger.LogInformation("Tạo đơn hàng POS thành công: {OrderCode}, Tổng tiền: {FinalAmount:N0} đ", order.OrderCode, finalAmount);

                return Ok(new CreateOrderResponseDto
                {
                    Success = true,
                    Message = "Tạo đơn hàng thành công!",
                    OrderId = order.Id,
                    OrderCode = order.OrderCode,
                    FinalAmount = finalAmount,
                    ChangeAmount = changeAmount
                });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                _logger.LogError(ex, "Lỗi khi tạo đơn hàng POS");
                return BadRequest(new CreateOrderResponseDto
                {
                    Success = false,
                    Message = ex.Message
                });
            }
        }

        // =========================================================================
        // 6. IN HÓA ĐƠN BÁN LẺ TẠI QUẦY POS: GET /POS/Print/{id}
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Print(Guid id)
        {
            var order = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.Creator)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Medicine)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Batch)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Unit)
                .Include(o => o.Transactions)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound("Không tìm thấy hóa đơn cần in.");
            }

            var itemsDto = order.Items.Select(i => new OrderDetailItemDto
            {
                MedicineId = i.MedicineId,
                MedicineCode = i.Medicine?.Code ?? "—",
                MedicineName = i.Medicine?.Name ?? "Bánh",
                ActiveIngredient = i.Medicine?.ActiveIngredient,
                IsPrescription = i.Medicine?.IsPrescription ?? false,
                BatchNumber = i.Batch?.BatchNumber ?? "—",
                ExpDate = i.Batch?.ExpDate ?? DateTime.MinValue,
                UnitName = i.Unit?.UnitName ?? "Đơn vị",
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                DiscountAmount = i.DiscountAmount,
                LineTotal = i.LineTotal
            }).ToList();

            var transactionsDto = order.Transactions
                .OrderByDescending(t => t.TransactionTime)
                .Select(t => new PaymentTransactionDto
                {
                    Id = t.Id,
                    PaymentMethod = t.PaymentMethod,
                    TransactionCode = t.TransactionCode,
                    Amount = t.Amount,
                    TransactionTime = t.TransactionTime,
                    Status = t.Status
                }).ToList();

            var viewModel = new OrderDetailViewModel
            {
                Id = order.Id,
                OrderCode = order.OrderCode,
                OrderDate = order.OrderDate,
                Channel = order.Channel,
                CustomerId = order.CustomerId,
                CustomerName = order.Customer != null ? order.Customer.FullName : (ExtractCustomerName(order.Note) ?? "Khách lẻ tại quầy"),
                CustomerPhone = order.Customer != null ? order.Customer.PhoneNumber : ExtractCustomerPhone(order.Note),
                CreatorName = order.Creator != null ? order.Creator.FullName : "Thu ngân / Bếp trưởng",
                ShippingAddress = order.ShippingAddress,
                Note = order.Note,
                TotalMerchandiseAmount = order.TotalMerchandiseAmount,
                DiscountAmount = order.DiscountAmount,
                ShippingFee = order.ShippingFee,
                FinalAmount = order.FinalAmount,
                PaymentStatus = order.PaymentStatus,
                OrderStatus = order.OrderStatus,
                Items = itemsDto,
                Transactions = transactionsDto
            };

            return View("~/Views/Order/Print.cshtml", viewModel);
        }

        private static string? ExtractCustomerName(string? note)
        {
            if (string.IsNullOrWhiteSpace(note)) return null;
            var match = System.Text.RegularExpressions.Regex.Match(note, @"\[Khách hàng:\s*([^-]+?)(?:\s*-\s*SĐT:.*)?\]");
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        private static string? ExtractCustomerPhone(string? note)
        {
            if (string.IsNullOrWhiteSpace(note)) return null;
            var match = System.Text.RegularExpressions.Regex.Match(note, @"SĐT:\s*([^\]]+)");
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }
    }
}
