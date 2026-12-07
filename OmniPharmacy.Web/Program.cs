using System;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Interfaces;
using OmniPharmacy.Infrastructure.Data;
using OmniPharmacy.Infrastructure.Repositories;
using OmniPharmacy.Infrastructure.Services;
using OmniPharmacy.Web.Authorization;

var builder = WebApplication.CreateBuilder(args);

// =========================================================================
// 1. CẤU HÌNH KẾT NỐI DATABASE VỚI SQL SERVER & WINDOWS AUTHENTICATION
// =========================================================================
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=DC-SRV2K25-13\\SQLEXPRESS;Database=OmniPharmacyDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        // Tối ưu hóa truy vấn có nhiều collection Include
        sqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
    }).UseSnakeCaseNamingConvention();
});

// =========================================================================
// 2. ĐĂNG KÝ DEPENDENCY INJECTION (DI) CHO CÁC SERVICES & REPOSITORIES
// =========================================================================
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IMenuAdminService, MenuAdminService>();
builder.Services.AddScoped<IFefoAllocationService, FefoAllocationService>();
builder.Services.AddScoped<IPrescriptionService, PrescriptionService>();
builder.Services.AddScoped<IDrugInteractionService, DrugInteractionService>();
builder.Services.AddScoped<ISmartSearchService, SmartSearchService>();
builder.Services.AddScoped<IRetailOpsService, RetailOpsService>();
builder.Services.AddScoped<IBirthdayLoyaltyService, BirthdayLoyaltyService>();
builder.Services.AddScoped<IFinanceAdminService, FinanceAdminService>();
builder.Services.AddHostedService<OmniPharmacy.Infrastructure.Workers.FefoExpiryMonitoringWorker>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddHttpContextAccessor();

// =========================================================================
// 3. CẤU HÌNH SESSION & DISTRIBUTED CACHE TRONG BỘ NHỚ
// =========================================================================
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// =========================================================================
// 4. CẤU HÌNH COOKIE AUTHENTICATION VÀ PHÂN QUYỀN
// =========================================================================
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = CookieSessionValidator.ValidateAsync
        };
    });

builder.Services.AddControllersWithViews();

var app = builder.Build();

// =========================================================================
// 5. CẤU HÌNH HTTP REQUEST PIPELINE (MIDDLEWARES)
// =========================================================================
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// =========================================================================
// 6. KHỞI TẠO DỮ LIỆU MẪU (SEED DATA)
// =========================================================================
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var passwordHasher = services.GetRequiredService<IPasswordHasherService>();
        await DataSeeder.SeedAsync(context, passwordHasher);

        var menuService = services.GetRequiredService<IMenuService>();
        await menuService.SeedDefaultMainNavAsync();
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Đã xảy ra lỗi trong quá trình khởi tạo dữ liệu mẫu (Seed Data).");
    }
}

app.Run();
