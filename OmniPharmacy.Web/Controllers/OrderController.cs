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
    [OmniPharmacy.Web.Authorization.HasPermission("ORDER.VIEW")]
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<OrderController> _logger;

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            WriteIndented = false
        };

        public OrderController(
            ApplicationDbContext context,
            IUnitOfWork unitOfWork,
            ILogger<OrderController> logger)
        {
            _context = context;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        // =========================================================================
        // 1. DANH SÁCH ĐƠN HÀNG: GET /Order hoặc /Order/Index
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Index(
            string? searchTerm,
            string? orderStatus,
            string? paymentStatus,
            string? channel,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1,
            int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 10;

            var baseQuery = _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.Creator)
                .Include(o => o.Items)
                .Include(o => o.Transactions)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                baseQuery = baseQuery.Where(o =>
                    o.OrderCode.ToLower().Contains(term) ||
                    (o.Customer != null && (o.Customer.FullName.ToLower().Contains(term) || o.Customer.PhoneNumber.Contains(term))) ||
                    (o.Note != null && o.Note.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(orderStatus))
            {
                baseQuery = baseQuery.Where(o => o.OrderStatus == orderStatus.Trim().ToUpper());
            }

            if (!string.IsNullOrWhiteSpace(paymentStatus))
            {
                baseQuery = baseQuery.Where(o => o.PaymentStatus == paymentStatus.Trim().ToUpper());
            }

            if (!string.IsNullOrWhiteSpace(channel))
            {
                baseQuery = baseQuery.Where(o => o.Channel == channel.Trim().ToUpper());
            }

            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc);
                baseQuery = baseQuery.Where(o => o.OrderDate >= fromUtc);
            }

            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
                baseQuery = baseQuery.Where(o => o.OrderDate <= toUtc);
            }

            // Thống kê nhanh tối ưu hóa trực tiếp trên SQL Server
            var stats = await _context.Orders
                .AsNoTracking()
                .GroupBy(o => 1)
                .Select(g => new
                {
                    TotalCount = g.Count(),
                    TotalRevenue = g.Where(o => o.OrderStatus == "COMPLETED").Sum(o => (decimal?)o.FinalAmount) ?? 0,
                    PendingCount = g.Count(o => o.OrderStatus == "PENDING"),
                    ShippingCount = g.Count(o => o.OrderStatus == "SHIPPING"),
                    CustomerReceivedCount = g.Count(o => o.OrderStatus == "CUSTOMER_RECEIVED"),
                    CompletedCount = g.Count(o => o.OrderStatus == "COMPLETED"),
                    CancelledCount = g.Count(o => o.OrderStatus == "CANCELLED")
                })
                .FirstOrDefaultAsync();

            var totalOrdersCount = stats?.TotalCount ?? 0;
            var totalRevenue = stats?.TotalRevenue ?? 0;
            var pendingOrdersCount = stats?.PendingCount ?? 0;
            var shippingOrdersCount = stats?.ShippingCount ?? 0;
            var customerReceivedOrdersCount = stats?.CustomerReceivedCount ?? 0;
            var completedOrdersCount = stats?.CompletedCount ?? 0;
            var cancelledOrdersCount = stats?.CancelledCount ?? 0;

            var totalCount = await baseQuery.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

            var orders = await baseQuery
                .OrderByDescending(o => o.OrderDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(o => new OrderListItemDto
                {
                    Id = o.Id,
                    OrderCode = o.OrderCode,
                    OrderDate = o.OrderDate,
                    CustomerName = o.Customer != null ? o.Customer.FullName : (ExtractCustomerName(o.Note) ?? "Khách lẻ tại quầy"),
                    CustomerPhone = o.Customer != null ? o.Customer.PhoneNumber : ExtractCustomerPhone(o.Note),
                    ShippingAddress = o.ShippingAddress,
                    CreatorName = o.Creator != null ? o.Creator.FullName : "Hệ thống",
                    Channel = o.Channel,
                    TotalItemsCount = o.Items.Count,
                    FinalAmount = o.FinalAmount,
                    PaymentMethod = o.Transactions.Select(t => t.PaymentMethod).FirstOrDefault() ?? "COD",
                    PaymentStatus = o.PaymentStatus,
                    OrderStatus = o.OrderStatus,
                    Note = o.Note
                })
                .ToListAsync();

            var viewModel = new OrderListViewModel
            {
                Orders = orders,
                CurrentPage = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                OrderStatus = orderStatus,
                PaymentStatus = paymentStatus,
                Channel = channel,
                FromDate = fromDate,
                ToDate = toDate,
                TotalOrdersCount = totalOrdersCount,
                TotalRevenue = totalRevenue,
                PendingOrdersCount = pendingOrdersCount,
                ShippingOrdersCount = shippingOrdersCount,
                CustomerReceivedOrdersCount = customerReceivedOrdersCount,
                CompletedOrdersCount = completedOrdersCount,
                CancelledOrdersCount = cancelledOrdersCount
            };

            return View(viewModel);
        }

        // =========================================================================
        // 2. CHI TIẾT ĐƠN HÀNG: GET /Order/Details/{id}
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Details(Guid id)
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
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            var itemsDto = order.Items.Select(i => new OrderDetailItemDto
            {
                MedicineId = i.MedicineId,
                MedicineCode = i.Medicine?.Code ?? "—",
                MedicineName = i.Medicine?.Name ?? "Món bánh đã ngừng bán",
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
                CustomerEmail = order.Customer?.Email,
                CreatorName = order.Creator != null ? order.Creator.FullName : "Hệ thống",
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

            return View(viewModel);
        }

        // =========================================================================
        // 3. IN HÓA ĐƠN BÁN LẺ: GET /Order/Print/{id}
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
                TempData["ErrorMessage"] = "Không tìm thấy hóa đơn.";
                return RedirectToAction(nameof(Index));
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

            return View(viewModel);
        }

        // =========================================================================
        // 4. HỦY ĐƠN HÀNG VÀ HOÀN TỒN KHO: POST /Order/Cancel/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [OmniPharmacy.Web.Authorization.HasPermission("ORDER.CANCEL")]
        public async Task<IActionResult> Cancel(Guid id, string? reason)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Unit)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
                }
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Index));
            }

            if (order.OrderStatus == "CANCELLED")
            {
                var msg = "Đơn hàng này đã bị hủy trước đó.";
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = false, message = msg });
                }
                TempData["WarningMessage"] = msg;
                return RedirectToAction(nameof(Details), new { id });
            }

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdStr, out var currentUserId))
            {
                var adminUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
                currentUserId = adminUser?.Id ?? Guid.Empty;
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                // 1. Hoàn lại số lượng tồn kho cho các MedicineBatch theo số lượng quy đổi
                foreach (var item in order.Items)
                {
                    var batch = await _context.MedicineBatches.FirstOrDefaultAsync(b => b.Id == item.BatchId);
                    if (batch != null)
                    {
                        var conversionRate = item.Unit?.ConversionRate > 0 ? item.Unit.ConversionRate : 1;
                        var refundBaseQty = item.Quantity * conversionRate;

                        batch.RemainingQuantity += refundBaseQty;
                        if (batch.RemainingQuantity > 0 && batch.Status == "EMPTY")
                        {
                            batch.Status = "ACTIVE";
                        }
                    }
                }

                // 2. Đổi trạng thái đơn hàng sang CANCELLED và REFUNDED
                var cancelNote = $"[ĐÃ HỦY lúc {DateTime.Now:dd/MM/yyyy HH:mm} bởi {User.Identity?.Name}. Lý do: {reason?.Trim() ?? "Yêu cầu từ khách/nhân viên"}]";
                order.OrderStatus = "CANCELLED";
                order.PaymentStatus = "REFUNDED";
                order.Note = string.Join(" | ", new[] { order.Note, cancelNote }.Where(s => !string.IsNullOrEmpty(s)));
                order.UpdatedAt = DateTimeOffset.UtcNow;

                // 3. Ghi AuditLog
                var auditLog = new AuditLog
                {
                    TableName = "orders",
                    RecordId = order.Id.ToString(),
                    Action = "CANCEL_ORDER",
                    ChangedBy = currentUserId,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = JsonSerializer.Serialize(new
                    {
                        order.OrderCode,
                        Status = "CANCELLED",
                        RefundAmount = order.FinalAmount,
                        Reason = reason
                    }, _jsonOptions),
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
                };

                await _unitOfWork.Repository<AuditLog>().AddAsync(auditLog);

                await _unitOfWork.CommitAsync();
                await _unitOfWork.CommitTransactionAsync();

                _logger.LogInformation("Hủy đơn hàng thành công: {OrderCode}, đã hoàn lại tồn kho.", order.OrderCode);

                var successMsg = $"Hủy đơn hàng {order.OrderCode} thành công! Số lượng bánh đã được hoàn lại vào kho.";
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = true, message = successMsg });
                }

                TempData["SuccessMessage"] = successMsg;
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                await _unitOfWork.RollbackTransactionAsync();
                _logger.LogError(ex, "Lỗi khi hủy đơn hàng ID {OrderId}", id);

                var errMsg = "Có lỗi xảy ra khi hủy đơn hàng: " + ex.Message;
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = false, message = errMsg });
                }

                TempData["ErrorMessage"] = errMsg;
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // =========================================================================
        // 5. XÁC NHẬN GIAO ĐƠN CHO SHIPPER (ĐƠN COD): POST /Order/ShipOrder/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [OmniPharmacy.Web.Authorization.HasPermission("ORDER.VIEW")]
        public async Task<IActionResult> ShipOrder(Guid id, string? shipperName, string? shipperPhone, string? shippingNote)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Index));
            }

            if (order.OrderStatus != "PENDING")
            {
                var msg = $"Đơn hàng hiện đang ở trạng thái {order.OrderStatus}, không thể chuyển sang giao hàng.";
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = msg });
                TempData["WarningMessage"] = msg;
                return RedirectToAction(nameof(Details), new { id });
            }

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid.TryParse(userIdStr, out var currentUserId);

            var shipperInfo = string.IsNullOrWhiteSpace(shipperName) ? "Shipper giao hàng nội thành" : shipperName.Trim();
            var phoneInfo = string.IsNullOrWhiteSpace(shipperPhone) ? "—" : shipperPhone.Trim();
            var noteMsg = $"[ĐÃ GIAO CHO SHIPPER: {shipperInfo} (SĐT: {phoneInfo}) lúc {DateTime.Now:dd/MM/yyyy HH:mm} bởi {User.Identity?.Name}" +
                          (string.IsNullOrWhiteSpace(shippingNote) ? "]" : $" - Ghi chú: {shippingNote.Trim()}]");

            order.OrderStatus = "SHIPPING";
            order.Note = string.Join(" | ", new[] { order.Note, noteMsg }.Where(s => !string.IsNullOrEmpty(s)));
            order.UpdatedAt = DateTimeOffset.UtcNow;

            // Ghi AuditLog
            var auditLog = new AuditLog
            {
                TableName = "orders",
                RecordId = order.Id.ToString(),
                Action = "SHIP_ORDER",
                ChangedBy = currentUserId == Guid.Empty ? null : currentUserId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { order.OrderCode, Status = "SHIPPING", Shipper = shipperInfo, Phone = phoneInfo }, _jsonOptions),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };
            await _context.AuditLogs.AddAsync(auditLog);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Đã bàn giao đơn hàng {OrderCode} cho Shipper {Shipper}", order.OrderCode, shipperInfo);

            var successMsg = $"Bàn giao đơn hàng {order.OrderCode} cho Shipper thành công! Đơn chuyển sang trạng thái Đang giao hàng.";
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true, message = successMsg });

            TempData["SuccessMessage"] = successMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        // =========================================================================
        // 5.1 DƯỢC SĨ XÁC NHẬN ĐÃ NHẬN TIỀN & GIAO SHIPPER (ĐƠN QR): POST /Order/ConfirmPaidAndShip/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [OmniPharmacy.Web.Authorization.HasPermission("ORDER.VIEW")]
        public async Task<IActionResult> ConfirmPaidAndShip(Guid id, string? shipperName, string? shipperPhone, string? shippingNote)
        {
            var order = await _context.Orders
                .Include(o => o.Transactions)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Index));
            }

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid.TryParse(userIdStr, out var currentUserId);

            var shipperInfo = string.IsNullOrWhiteSpace(shipperName) ? "Shipper giao hàng nội thành" : shipperName.Trim();
            var phoneInfo = string.IsNullOrWhiteSpace(shipperPhone) ? "—" : shipperPhone.Trim();
            var noteMsg = $"[Thu ngân {User.Identity?.Name} ĐÃ XÁC NHẬN NHẬN ĐỦ TIỀN & BÀN GIAO SHIPPER ({shipperInfo} - SĐT: {phoneInfo}) lúc {DateTime.Now:dd/MM/yyyy HH:mm}" +
                          (string.IsNullOrWhiteSpace(shippingNote) ? "]" : $" - Ghi chú: {shippingNote.Trim()}]");

            order.PaymentStatus = "PAID";
            order.OrderStatus = "SHIPPING";
            order.Note = string.Join(" | ", new[] { order.Note, noteMsg }.Where(s => !string.IsNullOrEmpty(s)));
            order.UpdatedAt = DateTimeOffset.UtcNow;

            foreach (var tx in order.Transactions)
            {
                tx.Status = "SUCCESS";
            }

            // Ghi AuditLog
            var auditLog = new AuditLog
            {
                TableName = "orders",
                RecordId = order.Id.ToString(),
                Action = "CONFIRM_PAID_AND_SHIP",
                ChangedBy = currentUserId == Guid.Empty ? null : currentUserId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new
                {
                    order.OrderCode,
                    PaymentStatus = "PAID",
                    OrderStatus = "SHIPPING",
                    Shipper = shipperInfo
                }, _jsonOptions),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };
            await _context.AuditLogs.AddAsync(auditLog);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Thu ngân xác nhận ĐÃ NHẬN TIỀN & GIAO SHIPPER cho đơn {OrderCode}", order.OrderCode);

            var successMsg = $"Xác nhận đã nhận đủ tiền và bàn giao đơn {order.OrderCode} cho Shipper thành công! Form thanh toán phía khách sẽ tự động đóng và chuyển về Hóa đơn.";
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true, message = successMsg });

            TempData["SuccessMessage"] = successMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        // =========================================================================
        // 6. XÁC NHẬN HOÀN THÀNH ĐƠN & NHẬN TIỀN: POST /Order/CompleteOrder/{id}
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [OmniPharmacy.Web.Authorization.HasPermission("ORDER.VIEW")]
        public async Task<IActionResult> CompleteOrder(Guid id, string? confirmationNote)
        {
            var order = await _context.Orders
                .Include(o => o.Transactions)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Index));
            }

            if (order.OrderStatus == "COMPLETED")
            {
                var msg = "Đơn hàng này đã được xác nhận hoàn thành trước đó.";
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = msg });
                TempData["WarningMessage"] = msg;
                return RedirectToAction(nameof(Details), new { id });
            }

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid.TryParse(userIdStr, out var currentUserId);

            var noteMsg = $"[XÁC NHẬN HOÀN TẤT & ĐÃ NHẬN TIỀN lúc {DateTime.Now:dd/MM/yyyy HH:mm} bởi {User.Identity?.Name}" +
                          (string.IsNullOrWhiteSpace(confirmationNote) ? "]" : $" - {confirmationNote.Trim()}]");

            order.OrderStatus = "COMPLETED";
            order.PaymentStatus = "PAID";
            order.Note = string.Join(" | ", new[] { order.Note, noteMsg }.Where(s => !string.IsNullOrEmpty(s)));
            order.UpdatedAt = DateTimeOffset.UtcNow;

            foreach (var tx in order.Transactions)
            {
                tx.Status = "SUCCESS";
            }

            // Ghi AuditLog
            var auditLog = new AuditLog
            {
                TableName = "orders",
                RecordId = order.Id.ToString(),
                Action = "COMPLETE_ORDER",
                ChangedBy = currentUserId == Guid.Empty ? null : currentUserId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { order.OrderCode, Status = "COMPLETED", PaymentStatus = "PAID" }, _jsonOptions),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };
            await _context.AuditLogs.AddAsync(auditLog);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Người bán hoàn tất đơn hàng {OrderCode} và ghi nhận thanh toán PAID", order.OrderCode);

            var successMsg = $"Xác nhận hoàn thành đơn hàng {order.OrderCode} và thu đủ tiền thành công! Hoàn tất quy trình bán và giao hàng online.";
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true, message = successMsg });

            TempData["SuccessMessage"] = successMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        // =========================================================================
        // HÀM TIỆN ÍCH TRÍCH XUẤT THÔNG TIN KHÁCH TỪ GHI CHÚ
        // =========================================================================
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
