using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Domain.Entities;

namespace OmniPharmacy.Infrastructure.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Banner> Banners => Set<Banner>();
        public DbSet<Menu> Menus => Set<Menu>();
        public DbSet<MenuItem> MenuItems => Set<MenuItem>();
        public DbSet<Page> Pages => Set<Page>();
        public DbSet<Article> Articles => Set<Article>();

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
        public DbSet<UserMenuItem> UserMenuItems => Set<UserMenuItem>();

        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<Medicine> Medicines => Set<Medicine>();
        public DbSet<MedicineUnit> MedicineUnits => Set<MedicineUnit>();
        public DbSet<MedicineBatch> MedicineBatches => Set<MedicineBatch>();
        public DbSet<WarehouseReceipt> WarehouseReceipts => Set<WarehouseReceipt>();
        public DbSet<ReceiptDetail> ReceiptDetails => Set<ReceiptDetail>();

        public DbSet<Cart> Carts => Set<Cart>();
        public DbSet<CartItem> CartItems => Set<CartItem>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<PrescriptionSubmission> PrescriptionSubmissions => Set<PrescriptionSubmission>();
        public DbSet<PrescriptionItem> PrescriptionItems => Set<PrescriptionItem>();
        public DbSet<DrugInteraction> DrugInteractions => Set<DrugInteraction>();

        public override int SaveChanges()
        {
            UpdateTimestamps();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            UpdateTimestamps();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void UpdateTimestamps()
        {
            foreach (var entry in ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State == EntityState.Modified)
                {
                    entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ================= 1. UI & CMS =================
            modelBuilder.Entity<Banner>(entity =>
            {
                entity.ToTable("banners");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
                entity.Property(e => e.Subtitle).HasMaxLength(255);
                entity.Property(e => e.Description);
                entity.Property(e => e.ButtonText).HasMaxLength(100);
                entity.Property(e => e.BadgeText).HasMaxLength(100);
                entity.Property(e => e.ImageUrl).HasMaxLength(1000).IsRequired();
                entity.Property(e => e.TargetUrl).HasMaxLength(1000);
                entity.Property(e => e.Position).HasMaxLength(50).HasDefaultValue("HOME_HERO");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
                entity.Property(e => e.FontFamily).HasMaxLength(100);
                entity.Property(e => e.TitleFontSize).HasDefaultValue(36);
                entity.Property(e => e.SubtitleFontSize).HasDefaultValue(15);
                entity.Property(e => e.DescriptionFontSize).HasDefaultValue(14);
                entity.Property(e => e.TextAlign).HasMaxLength(20);
                entity.Property(e => e.FrameStyle).HasMaxLength(100);
                entity.Property(e => e.BorderRadius).HasDefaultValue(22);
                entity.Property(e => e.BorderWidth).HasDefaultValue(1);
                entity.Property(e => e.BorderStyle).HasMaxLength(20);
                entity.Property(e => e.BorderColor).HasMaxLength(100);
                entity.Property(e => e.BgColor).HasMaxLength(100);
                entity.Property(e => e.BannerHeight).HasDefaultValue(360);
                entity.Property(e => e.BannerWidth).HasMaxLength(20);
                entity.Property(e => e.ImageFit).HasMaxLength(50);
                entity.Property(e => e.ImageHeight).HasDefaultValue(240);
                entity.Property(e => e.ImageWidth).HasDefaultValue(100);
                entity.Property(e => e.ImageShape).HasMaxLength(30);
                entity.Property(e => e.ImageZoom).HasDefaultValue(100);
                entity.Property(e => e.ImageOffsetX).HasDefaultValue(0.0);
                entity.Property(e => e.ImageOffsetY).HasDefaultValue(0.0);
                entity.Property(e => e.ImagePosition).HasMaxLength(50);
                entity.Property(e => e.LayoutType).HasMaxLength(50);
                entity.Property(e => e.TextColor).HasMaxLength(100);
                entity.Property(e => e.SubtitleColor).HasMaxLength(100);
                entity.Property(e => e.DescriptionColor).HasMaxLength(100);
                entity.Property(e => e.ButtonBgColor).HasMaxLength(100);
                entity.Property(e => e.ButtonTextColor).HasMaxLength(100);
            });

            modelBuilder.Entity<Menu>(entity =>
            {
                entity.ToTable("menus");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.Code).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<MenuItem>(entity =>
            {
                entity.ToTable("menu_items");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Title).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Url).HasMaxLength(500).IsRequired();
                entity.Property(e => e.Icon).HasMaxLength(100);
                entity.Property(e => e.NodePath).HasMaxLength(255);
                entity.Property(e => e.TargetType).HasMaxLength(50);
                entity.Property(e => e.CustomUrl).HasMaxLength(1000);
                entity.Property(e => e.BadgeText).HasMaxLength(50);
                entity.Property(e => e.RequiredPermission).HasMaxLength(100);
                entity.Property(e => e.DepthLevel).HasDefaultValue(1);
                entity.Property(e => e.IsTargetReachable).HasDefaultValue(true);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Menu)
                      .WithMany(m => m.Items)
                      .HasForeignKey(e => e.MenuId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Parent)
                      .WithMany(p => p.Children)
                      .HasForeignKey(e => e.ParentId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.NodePath)
                      .HasFilter("[node_path] IS NOT NULL");
            });

            modelBuilder.Entity<Page>(entity =>
            {
                entity.ToTable("pages");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
                entity.Property(e => e.Slug).HasMaxLength(255).IsRequired();
                entity.HasIndex(e => e.Slug).IsUnique();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<Article>(entity =>
            {
                entity.ToTable("articles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Title).HasMaxLength(255).IsRequired();
                entity.Property(e => e.Slug).HasMaxLength(255).IsRequired();
                entity.HasIndex(e => e.Slug).IsUnique();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            // ================= 2. RBAC & USERS =================
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
                entity.HasIndex(e => e.Username).IsUnique();
                entity.Property(e => e.PhoneNumber).HasMaxLength(20).IsRequired();
                entity.HasIndex(e => e.PhoneNumber).IsUnique();
                entity.Property(e => e.Email).HasMaxLength(255);
                entity.HasIndex(e => e.Email).IsUnique().HasFilter("[email] IS NOT NULL");
                entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
                entity.Property(e => e.PharmacistLicenseNo).HasMaxLength(50);
                entity.Property(e => e.DateOfBirth).HasColumnType("date");
                entity.Property(e => e.LoyaltyTierOverride).HasMaxLength(30);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<Role>(entity =>
            {
                entity.ToTable("roles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.Code).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<Permission>(entity =>
            {
                entity.ToTable("permissions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Code).HasMaxLength(100).IsRequired();
                entity.HasIndex(e => e.Code).IsUnique();
                entity.Property(e => e.ModuleGroup).HasMaxLength(50).IsRequired();
                entity.Property(e => e.Action).HasMaxLength(50).IsRequired();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<RolePermission>(entity =>
            {
                entity.ToTable("role_permissions");
                entity.HasKey(e => new { e.RoleId, e.PermissionId });
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Role)
                      .WithMany(r => r.RolePermissions)
                      .HasForeignKey(e => e.RoleId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Permission)
                      .WithMany(p => p.RolePermissions)
                      .HasForeignKey(e => e.PermissionId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.ToTable("user_roles");
                entity.HasKey(e => new { e.UserId, e.RoleId });
                entity.Property(e => e.AssignedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.User)
                      .WithMany(u => u.UserRoles)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Role)
                      .WithMany(r => r.UserRoles)
                      .HasForeignKey(e => e.RoleId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserPermission>(entity =>
            {
                entity.ToTable("user_permissions");
                entity.HasKey(e => new { e.UserId, e.PermissionId });
                entity.Property(e => e.AssignedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.User)
                      .WithMany(u => u.UserPermissions)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Permission)
                      .WithMany(p => p.UserPermissions)
                      .HasForeignKey(e => e.PermissionId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserMenuItem>(entity =>
            {
                entity.ToTable("user_menu_items");
                entity.HasKey(e => new { e.UserId, e.MenuItemId });
                entity.Property(e => e.AssignedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.User)
                      .WithMany(u => u.UserMenuItems)
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.MenuItem)
                      .WithMany(m => m.UserMenuItems)
                      .HasForeignKey(e => e.MenuItemId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ================= 3. PHARMACY & INVENTORY =================
            modelBuilder.Entity<Category>(entity =>
            {
                entity.ToTable("categories");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Slug).HasMaxLength(200).IsRequired();
                entity.HasIndex(e => e.Slug).IsUnique();
                entity.Property(e => e.NodePath).HasMaxLength(255);
                entity.Property(e => e.DiscountPercent).HasColumnName("discount_percent").HasDefaultValue(0);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Parent)
                      .WithMany(p => p.SubCategories)
                      .HasForeignKey(e => e.ParentId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.NodePath).HasFilter("[node_path] IS NOT NULL");
            });

            modelBuilder.Entity<Supplier>(entity =>
            {
                entity.ToTable("suppliers");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.SupplierCode).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.SupplierCode).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
                entity.Property(e => e.Phone).HasMaxLength(20).IsRequired();
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            });

            modelBuilder.Entity<Medicine>(entity =>
            {
                entity.ToTable("medicines");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.Code).IsUnique();
                entity.Property(e => e.RegistrationNo).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.RegistrationNo).IsUnique();
                entity.Property(e => e.Name).HasMaxLength(255).IsRequired();
                entity.Property(e => e.ActiveIngredient).HasMaxLength(500).IsRequired();
                entity.Property(e => e.Indications).HasMaxLength(2000);
                entity.Property(e => e.ImageUrl).HasMaxLength(500);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Category)
                      .WithMany(c => c.Medicines)
                      .HasForeignKey(e => e.CategoryId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<MedicineUnit>(entity =>
            {
                entity.ToTable("medicine_units");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.UnitName).HasMaxLength(50).IsRequired();
                entity.Property(e => e.ConversionRate).HasPrecision(18, 4);
                entity.Property(e => e.CostPrice).HasPrecision(18, 2);
                entity.Property(e => e.SalePrice).HasPrecision(18, 2);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasIndex(e => new { e.MedicineId, e.UnitName }).IsUnique();
                entity.HasIndex(e => e.Barcode).IsUnique().HasFilter("[barcode] IS NOT NULL");

                entity.HasOne(e => e.Medicine)
                      .WithMany(m => m.Units)
                      .HasForeignKey(e => e.MedicineId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<MedicineBatch>(entity =>
            {
                entity.ToTable("medicine_batches");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.BatchNumber).HasMaxLength(100).IsRequired();
                entity.Property(e => e.InitialQuantity).HasPrecision(18, 2);
                entity.Property(e => e.RemainingQuantity).HasPrecision(18, 2);
                entity.Property(e => e.ReservedQuantity).HasPrecision(18, 2).HasDefaultValue(0.00m);
                entity.Property(e => e.PurchasePrice).HasPrecision(18, 2);
                entity.Property(e => e.Status).HasMaxLength(50).HasDefaultValue("ACTIVE");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasIndex(e => new { e.MedicineId, e.BatchNumber }).IsUnique();

                // Filtered Index FEFO
                entity.HasIndex(e => new { e.MedicineId, e.ExpDate })
                      .HasDatabaseName("IX_medicine_batches_fefo_lookup")
                      .IncludeProperties(e => new { e.BatchNumber, e.RemainingQuantity, e.PurchasePrice })
                      .HasFilter("[remaining_quantity] > 0 AND [status] = 'ACTIVE'");

                entity.HasOne(e => e.Medicine)
                      .WithMany(m => m.Batches)
                      .HasForeignKey(e => e.MedicineId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<WarehouseReceipt>(entity =>
            {
                entity.ToTable("warehouse_receipts");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.ReceiptCode).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.ReceiptCode).IsUnique();
                entity.Property(e => e.TotalAmount).HasPrecision(18, 2);
                entity.Property(e => e.ImporterName).HasMaxLength(200);
                entity.Property(e => e.ReceiptDate).HasDefaultValueSql("SYSDATETIMEOFFSET()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Supplier)
                      .WithMany(s => s.Receipts)
                      .HasForeignKey(e => e.SupplierId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Creator)
                      .WithMany(u => u.CreatedReceipts)
                      .HasForeignKey(e => e.CreatedBy)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ReceiptDetail>(entity =>
            {
                entity.ToTable("receipt_details");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Quantity).HasPrecision(18, 2);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
                entity.Property(e => e.LineTotal)
                      .HasPrecision(18, 2)
                      .ValueGeneratedOnAddOrUpdate();

                entity.HasOne(e => e.Receipt)
                      .WithMany(r => r.Details)
                      .HasForeignKey(e => e.ReceiptId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Medicine).WithMany().HasForeignKey(e => e.MedicineId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Batch).WithMany(b => b.ReceiptDetails).HasForeignKey(e => e.BatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Unit).WithMany().HasForeignKey(e => e.UnitId).OnDelete(DeleteBehavior.Restrict);
            });

            // ================= 4. SALES & ORDERS =================
            modelBuilder.Entity<Cart>(entity =>
            {
                entity.ToTable("carts");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Channel).HasMaxLength(50).HasDefaultValue("WEB");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.User)
                      .WithMany()
                      .HasForeignKey(e => e.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CartItem>(entity =>
            {
                entity.ToTable("cart_items");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Quantity).HasPrecision(18, 2);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasIndex(e => new { e.CartId, e.MedicineId, e.UnitId }).IsUnique();

                entity.HasOne(e => e.Cart)
                      .WithMany(c => c.Items)
                      .HasForeignKey(e => e.CartId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Medicine).WithMany().HasForeignKey(e => e.MedicineId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Unit).WithMany().HasForeignKey(e => e.UnitId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Order>(entity =>
            {
                entity.ToTable("orders");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.OrderCode).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.OrderCode).IsUnique();
                entity.Property(e => e.Channel).HasMaxLength(50).HasDefaultValue("POS");
                entity.Property(e => e.TotalMerchandiseAmount).HasPrecision(18, 2);
                entity.Property(e => e.DiscountAmount).HasPrecision(18, 2);
                entity.Property(e => e.ShippingFee).HasPrecision(18, 2);
                entity.Property(e => e.FinalAmount).HasPrecision(18, 2);
                entity.Property(e => e.PaymentStatus).HasMaxLength(50).HasDefaultValue("UNPAID");
                entity.Property(e => e.OrderStatus).HasMaxLength(50).HasDefaultValue("COMPLETED");
                entity.Property(e => e.OrderDate).HasDefaultValueSql("SYSDATETIMEOFFSET()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Customer).WithMany(u => u.Orders).HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Creator).WithMany().HasForeignKey(e => e.CreatorId).OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.OrderDate).IsDescending();
            });

            modelBuilder.Entity<OrderItem>(entity =>
            {
                entity.ToTable("order_items");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Quantity).HasPrecision(18, 2);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
                entity.Property(e => e.DiscountAmount).HasPrecision(18, 2);
                entity.Property(e => e.LineTotal).HasPrecision(18, 2);

                entity.HasOne(e => e.Order)
                      .WithMany(o => o.Items)
                      .HasForeignKey(e => e.OrderId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Medicine).WithMany().HasForeignKey(e => e.MedicineId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Batch).WithMany(b => b.OrderItems).HasForeignKey(e => e.BatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Unit).WithMany().HasForeignKey(e => e.UnitId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PaymentTransaction>(entity =>
            {
                entity.ToTable("payment_transactions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.PaymentMethod).HasMaxLength(50).IsRequired();
                entity.Property(e => e.Amount).HasPrecision(18, 2);
                entity.Property(e => e.Status).HasMaxLength(50).HasDefaultValue("SUCCESS");
                entity.Property(e => e.TransactionTime).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Order)
                      .WithMany(o => o.Transactions)
                      .HasForeignKey(e => e.OrderId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.ToTable("audit_logs");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.TableName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.RecordId).HasMaxLength(100).IsRequired();
                entity.Property(e => e.Action).HasMaxLength(50).IsRequired();
                entity.Property(e => e.ChangedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.User)
                      .WithMany()
                      .HasForeignKey(e => e.ChangedBy)
                      .OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<PrescriptionSubmission>(entity =>
            {
                entity.ToTable("prescription_submissions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.SubmissionCode).HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.SubmissionCode).IsUnique();
                entity.Property(e => e.PatientName).HasMaxLength(255).IsRequired();
                entity.Property(e => e.PatientPhone).HasMaxLength(20).IsRequired();
                entity.Property(e => e.DoctorDiagnosis).HasMaxLength(500);
                entity.Property(e => e.HealthNotes).HasMaxLength(1000);
                entity.Property(e => e.PrescriptionImageUrl).HasMaxLength(1000).IsRequired();
                entity.Property(e => e.Status).HasMaxLength(50).HasDefaultValue("SUBMITTED");
                entity.Property(e => e.PharmacistNotes).HasMaxLength(2000);
                entity.Property(e => e.RejectionReason).HasMaxLength(1000);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.Customer)
                      .WithMany()
                      .HasForeignKey(e => e.CustomerId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(e => e.AssignedPharmacist)
                      .WithMany()
                      .HasForeignKey(e => e.AssignedPharmacistId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Order)
                      .WithOne(o => o.PrescriptionSubmission)
                      .HasForeignKey<PrescriptionSubmission>(e => e.OrderId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<PrescriptionItem>(entity =>
            {
                entity.ToTable("prescription_items");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.Quantity).HasPrecision(18, 2);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
                entity.Property(e => e.LineTotal).HasPrecision(18, 2);
                entity.Property(e => e.DosageInstruction).HasMaxLength(500);

                entity.HasOne(e => e.PrescriptionSubmission)
                      .WithMany(s => s.Items)
                      .HasForeignKey(e => e.PrescriptionSubmissionId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Medicine)
                      .WithMany()
                      .HasForeignKey(e => e.MedicineId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Unit)
                      .WithMany()
                      .HasForeignKey(e => e.UnitId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DrugInteraction>(entity =>
            {
                entity.ToTable("drug_interactions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.SeverityLevel).HasConversion<string>().HasMaxLength(30).IsRequired();
                entity.Property(e => e.WarningTitle).HasMaxLength(255).IsRequired();
                entity.Property(e => e.WarningMessage).HasMaxLength(1000).IsRequired();
                entity.Property(e => e.MechanismDescription).HasMaxLength(2000);
                entity.Property(e => e.ClinicalManagement).HasMaxLength(2000);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

                entity.HasOne(e => e.DrugA)
                      .WithMany(m => m.InteractionsAsDrugA)
                      .HasForeignKey(e => e.DrugAId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.DrugB)
                      .WithMany(m => m.InteractionsAsDrugB)
                      .HasForeignKey(e => e.DrugBId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.DrugAId, e.DrugBId });
            });
        }
    }
}
