using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class PrescriptionService : IPrescriptionService
    {
        private readonly ApplicationDbContext _context;

        public PrescriptionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<PrescriptionSubmission> CreateSubmissionAsync(
            PrescriptionUploadRequestDto dto,
            Guid? customerId,
            string uploadFolder,
            CancellationToken cancellationToken = default)
        {
            var code = $"RX-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
            string imageUrl = dto.PrescriptionImageUrl ?? "/images/prescriptions/sample-rx.svg";

            if (dto.PrescriptionFile != null && dto.PrescriptionFile.Length > 0)
            {
                if (!Directory.Exists(uploadFolder))
                {
                    Directory.CreateDirectory(uploadFolder);
                }

                var ext = Path.GetExtension(dto.PrescriptionFile.FileName).ToLowerInvariant();
                if (string.IsNullOrEmpty(ext)) ext = ".jpg";
                var uniqueName = $"{code}_{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadFolder, uniqueName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await dto.PrescriptionFile.CopyToAsync(stream, cancellationToken);
                }

                imageUrl = $"/uploads/prescriptions/{uniqueName}";
            }

            var submission = new PrescriptionSubmission
            {
                SubmissionCode = code,
                CustomerId = customerId,
                PatientName = dto.PatientName.Trim(),
                PatientPhone = dto.PatientPhone.Trim(),
                DoctorDiagnosis = dto.DoctorDiagnosis?.Trim(),
                HealthNotes = dto.HealthNotes?.Trim(),
                PrescriptionImageUrl = imageUrl,
                Status = "SUBMITTED",
                CreatedAt = DateTimeOffset.UtcNow
            };

            await _context.PrescriptionSubmissions.AddAsync(submission, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            return submission;
        }

        public async Task<List<PrescriptionListItemDto>> GetSubmissionsAsync(
            string? status = null,
            string? search = null,
            CancellationToken cancellationToken = default)
        {
            var query = _context.PrescriptionSubmissions
                .AsNoTracking()
                .Include(s => s.Customer)
                .Include(s => s.AssignedPharmacist)
                .Include(s => s.Order)
                .Include(s => s.Items)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(s => s.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.SubmissionCode.Contains(term) ||
                    s.PatientName.Contains(term) ||
                    s.PatientPhone.Contains(term) ||
                    (s.DoctorDiagnosis != null && s.DoctorDiagnosis.Contains(term)));
            }

            var list = await query
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new PrescriptionListItemDto
                {
                    Id = s.Id,
                    SubmissionCode = s.SubmissionCode,
                    CustomerId = s.CustomerId,
                    PatientName = s.PatientName,
                    PatientPhone = s.PatientPhone,
                    DoctorDiagnosis = s.DoctorDiagnosis,
                    HealthNotes = s.HealthNotes,
                    PrescriptionImageUrl = s.PrescriptionImageUrl,
                    Status = s.Status,
                    AssignedPharmacistId = s.AssignedPharmacistId,
                    AssignedPharmacistName = s.AssignedPharmacist != null ? s.AssignedPharmacist.FullName : null,
                    PharmacistNotes = s.PharmacistNotes,
                    RejectionReason = s.RejectionReason,
                    OrderId = s.OrderId,
                    OrderCode = s.Order != null ? s.Order.OrderCode : null,
                    OrderFinalAmount = s.Order != null ? s.Order.FinalAmount : null,
                    OrderStatus = s.Order != null ? s.Order.OrderStatus : null,
                    PaymentStatus = s.Order != null ? s.Order.PaymentStatus : null,
                    CreatedAt = s.CreatedAt,
                    ReviewedAt = s.ReviewedAt,
                    ItemCount = s.Items.Count
                })
                .ToListAsync(cancellationToken);

            return list;
        }

        public async Task<List<PrescriptionListItemDto>> GetCustomerPrescriptionsAsync(
            Guid customerId,
            CancellationToken cancellationToken = default)
        {
            return await _context.PrescriptionSubmissions
                .AsNoTracking()
                .Include(s => s.AssignedPharmacist)
                .Include(s => s.Order)
                .Include(s => s.Items)
                .Where(s => s.CustomerId == customerId)
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new PrescriptionListItemDto
                {
                    Id = s.Id,
                    SubmissionCode = s.SubmissionCode,
                    CustomerId = s.CustomerId,
                    PatientName = s.PatientName,
                    PatientPhone = s.PatientPhone,
                    DoctorDiagnosis = s.DoctorDiagnosis,
                    HealthNotes = s.HealthNotes,
                    PrescriptionImageUrl = s.PrescriptionImageUrl,
                    Status = s.Status,
                    AssignedPharmacistId = s.AssignedPharmacistId,
                    AssignedPharmacistName = s.AssignedPharmacist != null ? s.AssignedPharmacist.FullName : "Dược sĩ chuyên môn",
                    PharmacistNotes = s.PharmacistNotes,
                    RejectionReason = s.RejectionReason,
                    OrderId = s.OrderId,
                    OrderCode = s.Order != null ? s.Order.OrderCode : null,
                    OrderFinalAmount = s.Order != null ? s.Order.FinalAmount : null,
                    OrderStatus = s.Order != null ? s.Order.OrderStatus : null,
                    PaymentStatus = s.Order != null ? s.Order.PaymentStatus : null,
                    CreatedAt = s.CreatedAt,
                    ReviewedAt = s.ReviewedAt,
                    ItemCount = s.Items.Count
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<PrescriptionReviewDetailDto?> GetReviewDetailAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var submission = await _context.PrescriptionSubmissions
                .AsNoTracking()
                .Include(s => s.Customer)
                .Include(s => s.AssignedPharmacist)
                .Include(s => s.Order)
                .Include(s => s.Items)
                    .ThenInclude(i => i.Medicine)
                .Include(s => s.Items)
                    .ThenInclude(i => i.Unit)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (submission == null) return null;

            return new PrescriptionReviewDetailDto
            {
                Id = submission.Id,
                SubmissionCode = submission.SubmissionCode,
                CustomerId = submission.CustomerId,
                PatientName = submission.PatientName,
                PatientPhone = submission.PatientPhone,
                DoctorDiagnosis = submission.DoctorDiagnosis,
                HealthNotes = submission.HealthNotes,
                PrescriptionImageUrl = submission.PrescriptionImageUrl,
                Status = submission.Status,
                AssignedPharmacistId = submission.AssignedPharmacistId,
                AssignedPharmacistName = submission.AssignedPharmacist?.FullName,
                PharmacistNotes = submission.PharmacistNotes,
                RejectionReason = submission.RejectionReason,
                OrderId = submission.OrderId,
                OrderCode = submission.Order?.OrderCode,
                OrderFinalAmount = submission.Order?.FinalAmount,
                CreatedAt = submission.CreatedAt,
                ReviewedAt = submission.ReviewedAt,
                Items = submission.Items.Select(i => new PrescriptionPrescribeItemDto
                {
                    Id = i.Id,
                    MedicineId = i.MedicineId,
                    MedicineCode = i.Medicine?.Code ?? "—",
                    MedicineName = i.Medicine?.Name ?? "Thuốc",
                    ActiveIngredient = i.Medicine?.ActiveIngredient ?? "",
                    UnitId = i.UnitId,
                    UnitName = i.Unit?.UnitName ?? "Đơn vị",
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                    DosageInstruction = i.DosageInstruction
                }).ToList()
            };
        }

        public async Task<bool> AssignPharmacistAsync(
            Guid submissionId,
            Guid pharmacistId,
            CancellationToken cancellationToken = default)
        {
            var submission = await _context.PrescriptionSubmissions.FindAsync(new object[] { submissionId }, cancellationToken);
            if (submission == null) return false;

            submission.AssignedPharmacistId = pharmacistId;
            if (submission.Status == "SUBMITTED")
            {
                submission.Status = "UNDER_REVIEW";
            }
            submission.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<Order> ConvertToOrderAsync(
            PrescriptionConvertToOrderRequestDto request,
            Guid pharmacistId,
            CancellationToken cancellationToken = default)
        {
            var submission = await _context.PrescriptionSubmissions
                .Include(s => s.Items)
                .FirstOrDefaultAsync(s => s.Id == request.SubmissionId, cancellationToken);

            if (submission == null)
            {
                throw new InvalidOperationException("Không tìm thấy đơn thuốc yêu cầu thẩm định.");
            }

            if (request.Items == null || request.Items.Count == 0)
            {
                throw new InvalidOperationException("Cần bốc ít nhất một sản phẩm thuốc theo toa bác sĩ.");
            }

            // 1. Tạo Đơn hàng mới
            var orderCode = $"RX-ORD-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
            decimal merchandiseTotal = request.Items.Sum(i => i.Quantity * i.UnitPrice);
            decimal shippingFee = 0m; // Miễn phí giao hàng toa thuốc
            decimal finalAmount = merchandiseTotal + shippingFee;

            var shippingAddress = !string.IsNullOrWhiteSpace(request.ShippingAddress)
                ? request.ShippingAddress.Trim()
                : $"Khách đặt theo toa ({submission.PatientName} - {submission.PatientPhone})";

            var order = new Order
            {
                OrderCode = orderCode,
                Channel = "PRESCRIPTION",
                CustomerId = submission.CustomerId,
                CreatorId = pharmacistId,
                OrderDate = DateTimeOffset.UtcNow,
                TotalMerchandiseAmount = merchandiseTotal,
                DiscountAmount = 0m,
                ShippingFee = shippingFee,
                FinalAmount = finalAmount,
                PaymentStatus = "UNPAID",
                OrderStatus = "CONFIRMED", // Dược sĩ đã thẩm định duyệt đơn
                ShippingAddress = shippingAddress,
                Note = $"[Toa Thuốc: {submission.SubmissionCode}] {request.PharmacistNotes}".Trim()
            };

            await _context.Orders.AddAsync(order, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // 2. Phân bổ lô FEFO và tạo OrderItems
            var medIds = request.Items.Select(i => i.MedicineId).Distinct().ToList();
            var batches = await _context.MedicineBatches
                .Where(b => medIds.Contains(b.MedicineId) && b.Status == "ACTIVE" && b.RemainingQuantity > 0)
                .OrderBy(b => b.ExpDate)
                .ToListAsync(cancellationToken);

            foreach (var item in request.Items)
            {
                // Tìm lô còn hạn dùng gần nhất (FEFO)
                var batch = batches.FirstOrDefault(b => b.MedicineId == item.MedicineId && b.RemainingQuantity >= item.Quantity)
                            ?? batches.FirstOrDefault(b => b.MedicineId == item.MedicineId)
                            ?? await _context.MedicineBatches.FirstOrDefaultAsync(b => b.MedicineId == item.MedicineId, cancellationToken);

                if (batch == null)
                {
                    // Fallback tạo lô mặc định nếu kho chưa nhập
                    batch = new MedicineBatch
                    {
                        MedicineId = item.MedicineId,
                        BatchNumber = $"LOT-AUTO-{DateTime.UtcNow:yyyyMM}",
                        MfgDate = DateTime.UtcNow.AddMonths(-1),
                        ExpDate = DateTime.UtcNow.AddYears(2),
                        InitialQuantity = 1000,
                        RemainingQuantity = 1000,
                        PurchasePrice = item.UnitPrice * 0.7m,
                        Status = "ACTIVE"
                    };
                    await _context.MedicineBatches.AddAsync(batch, cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                }

                var orderItem = new OrderItem
                {
                    OrderId = order.Id,
                    MedicineId = item.MedicineId,
                    BatchId = batch.Id,
                    UnitId = item.UnitId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    DiscountAmount = 0m,
                    LineTotal = item.Quantity * item.UnitPrice
                };
                await _context.OrderItems.AddAsync(orderItem, cancellationToken);

                // Trừ tồn kho lô FEFO
                if (batch.RemainingQuantity >= item.Quantity)
                {
                    batch.RemainingQuantity -= item.Quantity;
                }
            }

            // 3. Cập nhật PrescriptionSubmission & Items
            _context.PrescriptionItems.RemoveRange(submission.Items);

            foreach (var item in request.Items)
            {
                var presItem = new PrescriptionItem
                {
                    PrescriptionSubmissionId = submission.Id,
                    MedicineId = item.MedicineId,
                    UnitId = item.UnitId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    LineTotal = item.Quantity * item.UnitPrice,
                    DosageInstruction = item.DosageInstruction
                };
                await _context.PrescriptionItems.AddAsync(presItem, cancellationToken);
            }

            submission.OrderId = order.Id;
            submission.Status = "ORDER_CREATED";
            submission.AssignedPharmacistId = pharmacistId;
            submission.PharmacistNotes = request.PharmacistNotes;
            submission.ReviewedAt = DateTimeOffset.UtcNow;
            submission.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            return order;
        }

        public async Task<bool> RejectSubmissionAsync(
            PrescriptionRejectRequestDto request,
            Guid pharmacistId,
            CancellationToken cancellationToken = default)
        {
            var submission = await _context.PrescriptionSubmissions.FindAsync(new object[] { request.SubmissionId }, cancellationToken);
            if (submission == null) return false;

            submission.Status = "REJECTED";
            submission.RejectionReason = request.Reason.Trim();
            submission.AssignedPharmacistId = pharmacistId;
            submission.ReviewedAt = DateTimeOffset.UtcNow;
            submission.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<List<MedicineSearchItemDto>> SearchMedicinesForPrescriptionAsync(
            string term,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new List<MedicineSearchItemDto>();
            }

            var clean = term.Trim().ToLower();

            var medicines = await _context.Medicines
                .AsNoTracking()
                .Include(m => m.Units)
                .Where(m => m.IsActive &&
                    (m.Name.ToLower().Contains(clean) ||
                     m.Code.ToLower().Contains(clean) ||
                     m.ActiveIngredient.ToLower().Contains(clean)))
                .Take(10)
                .ToListAsync(cancellationToken);

            return medicines.Select(m => new MedicineSearchItemDto
            {
                Id = m.Id,
                Code = m.Code,
                Name = m.Name,
                ActiveIngredient = m.ActiveIngredient,
                IsPrescription = m.IsPrescription,
                ImageUrl = m.ImageUrl ?? "/images/medicines/medicine-default.png",
                Units = m.Units.Select(u => new PrescriptionMedicineUnitOptionDto
                {
                    Id = u.Id,
                    UnitName = u.UnitName,
                    SalePrice = u.SalePrice,
                    IsBaseUnit = u.IsBaseUnit
                }).ToList()
            }).ToList();
        }
    }
}

