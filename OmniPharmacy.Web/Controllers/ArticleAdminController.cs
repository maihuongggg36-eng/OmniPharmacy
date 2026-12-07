using OmniPharmacy.Web.Authorization;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("ARTICLE:VIEW")]
    public class ArticleAdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ArticleAdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? search)
        {
            ViewData["Title"] = "Bài Viết & Cẩm Nang Y Dược";
            var query = _context.Articles.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(a => a.Title.ToLower().Contains(s) || a.AuthorName!.ToLower().Contains(s));
            }

            var articles = await query.OrderByDescending(a => a.PublishedAt ?? a.CreatedAt).ToListAsync();
            ViewBag.CurrentSearch = search;
            return View(articles);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Article article)
        {
            if (string.IsNullOrWhiteSpace(article.Title))
            {
                TempData["ErrorMessage"] = "Tiêu đề bài viết không được để trống!";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(article.Slug))
            {
                article.Slug = GenerateSlug(article.Title);
            }

            if (string.IsNullOrWhiteSpace(article.AuthorName))
            {
                article.AuthorName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Bếp trưởng Hương Cake";
            }

            article.CreatedAt = DateTimeOffset.UtcNow;
            article.PublishedAt = article.IsPublished ? DateTimeOffset.UtcNow : null;

            await _context.Articles.AddAsync(article);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã tạo bài viết cẩm nang làm bánh mới thành công!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublish(Guid id)
        {
            var article = await _context.Articles.FindAsync(id);
            if (article != null)
            {
                article.IsPublished = !article.IsPublished;
                article.PublishedAt = article.IsPublished ? DateTimeOffset.UtcNow : null;
                article.UpdatedAt = DateTimeOffset.UtcNow;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Đã cập nhật trạng thái hiển thị: {(article.IsPublished ? "Đã xuất bản" : "Lưu nháp")}!";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            var article = await _context.Articles.FindAsync(id);
            if (article != null)
            {
                _context.Articles.Remove(article);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa bài viết thành công!";
            }
            return RedirectToAction(nameof(Index));
        }

        private static string GenerateSlug(string title)
        {
            var str = title.ToLower().Trim();
            string[] vietnamese = { "aáàảãạăắằẳẵặâấầẩẫậ", "dđ", "eéèẻẽẹêếềểễệ", "iíìỉĩị", "oóòỏõọôốồổỗộơớờởỡợ", "uúùủũụưứừửữự", "yýỳỷỹỵ" };
            string[] normal = { "a", "d", "e", "i", "o", "u", "y" };
            for (int i = 0; i < vietnamese.Length; i++)
            {
                foreach (var c in vietnamese[i])
                {
                    str = str.Replace(c, normal[i][0]);
                }
            }
            str = System.Text.RegularExpressions.Regex.Replace(str, @"[^a-z0-9\s-]", "");
            str = System.Text.RegularExpressions.Regex.Replace(str, @"\s+", "-").Trim('-');
            return $"{str}-{DateTime.UtcNow.Ticks.ToString()[^5..]}";
        }
    }
}
