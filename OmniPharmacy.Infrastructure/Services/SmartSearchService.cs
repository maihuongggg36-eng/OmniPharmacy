using System;
using System.Collections.Generic;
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
    public class SmartSearchService : ISmartSearchService
    {
        private readonly ApplicationDbContext _context;

        public SmartSearchService(ApplicationDbContext context)
        {
            _context = context;
        }

        private static string ResolveCakeImageUrl(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl) ||
                imageUrl.Contains("medicine-default.", StringComparison.OrdinalIgnoreCase))
            {
                return "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
            }
            return imageUrl;
        }

        public async Task<SmartSearchSuggestResponseDto> GetSuggestionsAsync(string? keyword, CancellationToken cancellationToken = default)
        {
            var response = new SmartSearchSuggestResponseDto
            {
                Keyword = keyword?.Trim() ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(keyword) || keyword.Trim().Length < 2)
            {
                return response;
            }

            var kw = keyword.Trim().ToLower();

            // 1. Quét đa chiều danh mục thuốc (Biệt dược, Hoạt chất, Triệu chứng/Chỉ định, Số ĐK, Danh mục)
            var baseQuery = _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && (
                    m.Name.ToLower().Contains(kw) ||
                    m.ActiveIngredient.ToLower().Contains(kw) ||
                    (m.Indications != null && m.Indications.ToLower().Contains(kw)) ||
                    m.RegistrationNo.ToLower().Contains(kw) ||
                    m.Category.Name.ToLower().Contains(kw)
                ));

            response.TotalMatches = await baseQuery.CountAsync(cancellationToken);

            // Tải dữ liệu Top 6 với độ ưu tiên (tên trùng hoặc bắt đầu bằng keyword xếp trước)
            var matchedMedicines = await baseQuery
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderByDescending(m => m.Name.ToLower().StartsWith(kw))
                .ThenByDescending(m => m.Name.ToLower().Contains(kw))
                .ThenByDescending(m => m.ActiveIngredient.ToLower().Contains(kw))
                .Take(6)
                .ToListAsync(cancellationToken);

            var nowUtc = DateTime.UtcNow;

            response.Medicines = matchedMedicines.Select(m =>
            {
                var primaryUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
                var availableBase = m.Batches
                    .Where(b => b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                    .Sum(b => b.RemainingQuantity);
                var conv = (primaryUnit != null && primaryUnit.ConversionRate > 0) ? primaryUnit.ConversionRate : 1m;
                var inStock = Math.Floor(availableBase / conv) >= 1m;

                return new SmartSearchMedicineItemDto
                {
                    Id = m.Id,
                    Code = m.Code,
                    Name = m.Name,
                    ActiveIngredient = m.ActiveIngredient,
                    Indications = m.Indications,
                    DosageForm = m.DosageForm,
                    PackagingSpec = m.PackagingSpec,
                    ImageUrl = ResolveCakeImageUrl(m.ImageUrl),
                    IsPrescription = m.IsPrescription,
                    SalePrice = primaryUnit?.SalePrice ?? 0,
                    UnitName = primaryUnit?.UnitName ?? "Cái",
                    CategoryName = m.Category?.Name ?? "Bánh ngọt & Pastry",
                    Url = $"/Home/Detail/{m.Id}",
                    InStock = inStock
                };
            }).ToList();

            // 2. Gợi ý Hoạt chất liên quan (Active Ingredients)
            // Lấy các hoạt chất chính chứa từ khóa hoặc từ các thuốc tìm được
            var ingredientCandidates = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && (m.ActiveIngredient.ToLower().Contains(kw) || m.Name.ToLower().Contains(kw)))
                .Select(m => m.ActiveIngredient)
                .Distinct()
                .Take(10)
                .ToListAsync(cancellationToken);

            var ingredientList = new List<SmartSearchIngredientItemDto>();
            foreach (var ing in ingredientCandidates.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(3))
            {
                // Rút gọn tên hoạt chất nếu quá dài hoặc chứa hàm lượng (lấy tên chính trước dấu + hoặc phẩy)
                var displayIng = ing.Split('+', ',')[0].Trim();
                if (string.IsNullOrWhiteSpace(displayIng)) displayIng = ing;

                var count = await _context.Medicines
                    .AsNoTracking()
                    .CountAsync(m => m.IsActive && m.ActiveIngredient.Contains(displayIng), cancellationToken);

                ingredientList.Add(new SmartSearchIngredientItemDto
                {
                    ActiveIngredient = displayIng,
                    MedicineCount = count,
                    SearchUrl = $"/Home/Search?q={Uri.EscapeDataString(displayIng)}"
                });
            }
            response.ActiveIngredients = ingredientList.DistinctBy(i => i.ActiveIngredient).Take(3).ToList();

            // 3. Gợi ý Chuyên mục Bệnh lý & Công dụng liên quan
            // Quét các Category có tên chứa keyword hoặc chứa các thuốc thỏa mãn keyword
            var matchedCategories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive && (
                    c.Name.ToLower().Contains(kw) ||
                    c.Medicines.Any(m => m.IsActive && (
                        (m.Indications != null && m.Indications.ToLower().Contains(kw)) ||
                        m.Name.ToLower().Contains(kw) ||
                        m.ActiveIngredient.ToLower().Contains(kw)
                    ))
                ))
                .Select(c => new SmartSearchIndicationCategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Slug = c.Slug,
                    MatchedSymptom = c.Name,
                    MedicineCount = c.Medicines.Count(m => m.IsActive),
                    Url = $"/Home/Search?categoryId={c.Id}&q={Uri.EscapeDataString(kw)}"
                })
                .Take(3)
                .ToListAsync(cancellationToken);

            response.RelatedCategories = matchedCategories;

            return response;
        }

        public async Task<List<ClientMedicineCardDto>> SearchMedicinesAsync(string? keyword, bool? isPrescription, Guid? categoryId, CancellationToken cancellationToken = default)
        {
            var query = _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive)
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(m =>
                    m.Name.ToLower().Contains(kw) ||
                    m.ActiveIngredient.ToLower().Contains(kw) ||
                    (m.Indications != null && m.Indications.ToLower().Contains(kw)) ||
                    m.RegistrationNo.ToLower().Contains(kw) ||
                    m.Category.Name.ToLower().Contains(kw));
            }

            if (isPrescription.HasValue)
            {
                query = query.Where(m => m.IsPrescription == isPrescription.Value);
            }

            if (categoryId.HasValue)
            {
                query = query.Where(m => m.CategoryId == categoryId.Value);
            }

            var list = await query
                .OrderByDescending(m => m.UpdatedAt ?? m.CreatedAt)
                .ToListAsync(cancellationToken);

            var nowUtc = DateTime.UtcNow;

            return list.Select(m =>
            {
                var primaryUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
                var availableBase = m.Batches
                    .Where(b => b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                    .Sum(b => b.RemainingQuantity);
                var conv = (primaryUnit != null && primaryUnit.ConversionRate > 0) ? primaryUnit.ConversionRate : 1m;
                var availableQty = Math.Floor(availableBase / conv);

                return new ClientMedicineCardDto
                {
                    Id = m.Id,
                    Code = m.Code,
                    Name = m.Name,
                    CategoryName = m.Category?.Name ?? "Bánh ngọt & Pastry",
                    CategorySlug = m.Category?.Slug ?? "",
                    ActiveIngredient = m.ActiveIngredient,
                    Indications = m.Indications,
                    RegistrationNo = m.RegistrationNo,
                    DosageForm = m.DosageForm,
                    PackagingSpec = m.PackagingSpec,
                    Manufacturer = m.Manufacturer,
                    OriginCountry = m.OriginCountry,
                    IsPrescription = m.IsPrescription,
                    PrimaryUnitId = primaryUnit?.Id ?? Guid.Empty,
                    PrimaryUnitName = primaryUnit?.UnitName ?? "Cái",
                    SalePrice = primaryUnit?.SalePrice ?? 0,
                    DiscountPercent = m.Category?.DiscountPercent ?? 0,
                    TotalAvailableQuantity = availableQty,
                    ImageUrl = ResolveCakeImageUrl(m.ImageUrl)
                };
            }).ToList();
        }
    }
}

