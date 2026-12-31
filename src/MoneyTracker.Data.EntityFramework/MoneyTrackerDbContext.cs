using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoneyTracker.Data;
using MoneyTracker.Data.Base;
using System.Security.Claims;

namespace MoneyTracker.Data.EntityFramework
{
    public class MoneyTrackerDbContext : DbContext
    {
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public DbSet<Payment> Payments { get; set; }
        public DbSet<PaymentCategory> PaymentCategories { get; set; }
        public DbSet<Income> Incomes { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<AccountType> AccountTypes { get; set; }
        public DbSet<Receivable> Receivables { get; set; }
        public DbSet<Budget> Budgets { get; set; }
        public DbSet<BudgetCategory> BudgetCategories { get; set; }
        public DbSet<AmazonOrder> AmazonOrders { get; set; }
        public DbSet<AmazonOrderItem> AmazonOrderItems { get; set; }
        public DbSet<AmazonCharge> AmazonCharges { get; set; }
        public DbSet<ProjectionBenchmark> ProjectionBenchmarks { get; set; }

        public DbSet<ForecastExpense> ForecastExpenses { get; set; }
        public DbSet<ForecastIncome> ForecastIncomes { get; set; }
        public DbSet<ForecastRecurrenceRuleType> ForecastRecurrenceRuleTypes { get; set; }
        public DbSet<ForecastOccurrenceStatus> ForecastOccurrenceStatuses { get; set; }

        public DbSet<ForecastOccurrence> ForecastOccurrences { get; set; }

        public DbSet<User> Users { get; set; }
        public DbSet<UserRefreshToken> UserRefreshTokens { get; set; }
        public DbSet<UserPasswordHistory> UserPasswordHistories { get; set; }

        public MoneyTrackerDbContext(DbContextOptions<MoneyTrackerDbContext> options, IHttpContextAccessor? httpContextAccessor = null)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            ConfigureUserEntity(modelBuilder.Entity<User>());
            ConfigureUserRefreshTokenEntity(modelBuilder.Entity<UserRefreshToken>());
            ConfigureUserPasswordHistoryEntity(modelBuilder.Entity<UserPasswordHistory>());
            ConfigurePaymentEntity(modelBuilder.Entity<Payment>());
            ConfigureIncomeEntity(modelBuilder.Entity<Income>());
            ConfigurePaymentCategoryEntity(modelBuilder.Entity<PaymentCategory>());
            ConfigureForecastExpenseEntity(modelBuilder.Entity<ForecastExpense>());
            ConfigureForecastIncomeEntity(modelBuilder.Entity<ForecastIncome>());
            ConfigureForecastRecurrenceRuleTypeEntity(modelBuilder.Entity<ForecastRecurrenceRuleType>());
            ConfigureForecastOccurrenceStatusEntity(modelBuilder.Entity<ForecastOccurrenceStatus>());
            ConfigureForecastOccurrenceEntity(modelBuilder.Entity<ForecastOccurrence>());
            ConfigureAccountTypeEntity(modelBuilder.Entity<AccountType>());
            ConfigureAccountEntity(modelBuilder.Entity<Account>());
            ConfigureReceivableEntity(modelBuilder.Entity<Receivable>());
            ConfigureBudgetEntity(modelBuilder.Entity<Budget>());
            ConfigureBudgetCategoryEntity(modelBuilder.Entity<BudgetCategory>());
            ConfigureAmazonOrderEntity(modelBuilder.Entity<AmazonOrder>());
            ConfigureAmazonOrderItemEntity(modelBuilder.Entity<AmazonOrderItem>());
            ConfigureAmazonChargeEntity(modelBuilder.Entity<AmazonCharge>());
            ConfigureProjectionBenchmarkEntity(modelBuilder.Entity<ProjectionBenchmark>());
        }

        private static void ConfigureProjectionBenchmarkEntity(EntityTypeBuilder<ProjectionBenchmark> entity)
        {
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => e.Year)
                .IsUnique();

            foreach (var amount in new[]
            {
                nameof(ProjectionBenchmark.StartingBalance), nameof(ProjectionBenchmark.OpenReceivables),
                nameof(ProjectionBenchmark.Investments), nameof(ProjectionBenchmark.RecordedIncome),
                nameof(ProjectionBenchmark.RecordedExpenses), nameof(ProjectionBenchmark.PendingIncome),
                nameof(ProjectionBenchmark.PendingExpenses), nameof(ProjectionBenchmark.BudgetReserve),
                nameof(ProjectionBenchmark.ProjectedBalance)
            })
            {
                entity.Property<decimal>(amount).HasPrecision(18, 2);
            }

            ConfigureAuditedEntity(entity);
        }

        private static void ConfigureAmazonOrderEntity(EntityTypeBuilder<AmazonOrder> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.OrderNumber)
                .IsRequired()
                .HasMaxLength(40);

            entity.HasIndex(e => e.OrderNumber)
                .IsUnique();

            entity.HasMany(e => e.Items)
                .WithOne(e => e.AmazonOrder)
                .HasForeignKey(e => e.AmazonOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Charges)
                .WithOne(e => e.AmazonOrder)
                .HasForeignKey(e => e.AmazonOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            ConfigureAuditedEntity(entity);
        }

        private static void ConfigureAmazonOrderItemEntity(EntityTypeBuilder<AmazonOrderItem> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(e => e.Price)
                .HasPrecision(18, 2);
        }

        private static void ConfigureAmazonChargeEntity(EntityTypeBuilder<AmazonCharge> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(60);

            // Payments are soft-deleted; a hard delete just leaves the charge to reconcile again.
            entity.HasOne(e => e.Payment)
                .WithMany()
                .HasForeignKey(e => e.PaymentId)
                .OnDelete(DeleteBehavior.SetNull);

            // Recognises a charge pasted again in a later export.
            entity.HasIndex(e => new { e.AmazonOrderId, e.ChargeDate, e.Amount, e.Sequence })
                .IsUnique();

            // A card payment explains one Amazon charge only.
            entity.HasIndex(e => e.PaymentId)
                .IsUnique()
                .HasFilter("[PaymentId] IS NOT NULL");

            entity.HasIndex(e => e.ChargeDate);

            ConfigureAuditedEntity(entity);
        }

        private static void ConfigureBudgetEntity(EntityTypeBuilder<Budget> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.MonthlyAmount)
                .HasPrecision(18, 2);

            entity.HasMany(e => e.Categories)
                .WithOne(e => e.Budget)
                .HasForeignKey(e => e.BudgetId)
                .OnDelete(DeleteBehavior.Cascade);

            ConfigureAuditedEntity(entity);
            ConfigureSoftDeleteEntity(entity);
        }

        private static void ConfigureBudgetCategoryEntity(EntityTypeBuilder<BudgetCategory> entity)
        {
            entity.HasKey(e => new { e.BudgetId, e.PaymentCategoryId });

            // Categories are hard-deleted: their budget links go with them.
            entity.HasOne(e => e.PaymentCategory)
                .WithMany()
                .HasForeignKey(e => e.PaymentCategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.PaymentCategoryId);

            // Matches the soft-delete filter of the parent budget.
            entity.HasQueryFilter(e => !e.Budget.IsDeleted);
        }

        private static void ConfigureReceivableEntity(EntityTypeBuilder<Receivable> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Counterparty)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.Property(e => e.StartDate)
                .IsRequired();

            ConfigureAuditedEntity(entity);
            ConfigureSoftDeleteEntity(entity);

            entity.HasIndex(e => new { e.ClosedDate, e.ExpectedCloseDate });
        }

        private static void ConfigureAccountTypeEntity(EntityTypeBuilder<AccountType> entity)
        {
            ConfigureContextEntity(entity);
        }

        private static void ConfigureAccountEntity(EntityTypeBuilder<Account> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Balance)
                .HasPrecision(18, 2);

            entity.Property(e => e.InvestedAmount)
                .HasPrecision(18, 2);

            entity.Property(e => e.BalanceDate)
                .IsRequired();

            entity.HasOne(e => e.AccountType)
                .WithMany()
                .HasForeignKey(e => e.AccountTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            ConfigureAuditedEntity(entity);
            ConfigureSoftDeleteEntity(entity);

            entity.HasIndex(e => e.AccountTypeId);
        }

        private static void ConfigureUserEntity(EntityTypeBuilder<User> entity)
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Username)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(e => e.PasswordHash)
                .IsRequired();

            ConfigureAuditedEntity(entity);

            entity.HasIndex(e => e.Username)
                .IsUnique();
        }

        private static void ConfigureUserRefreshTokenEntity(EntityTypeBuilder<UserRefreshToken> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.Property(e => e.ExpiresAt)
                .IsRequired();

            entity.Property(e => e.ReplacedByTokenHash)
                .HasMaxLength(64);

            // Optimistic concurrency: two concurrent rotations/revocations of the same token
            // cannot both succeed (the second UPDATE matches no rows).
            entity.Property(e => e.RevokedAt)
                .IsConcurrencyToken();

            entity.HasOne(e => e.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.TokenHash)
                .IsUnique();

            entity.HasIndex(e => new { e.UserId, e.ExpiresAt });
        }

        private static void ConfigureUserPasswordHistoryEntity(EntityTypeBuilder<UserPasswordHistory> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.PasswordHash)
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.HasOne(e => e.User)
                .WithMany(u => u.PasswordHistories)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        }

        private static void ConfigurePaymentEntity(EntityTypeBuilder<Payment> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.DescriptionNormalized)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.Property(e => e.Date)
                .IsRequired();

            entity.Property(e => e.IsOneShot);

            entity.HasOne(e => e.PaymentCategory)
                .WithMany(pc => pc.Payments)
                .HasForeignKey(e => e.PaymentCategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            ConfigureAuditedEntity(entity);
            ConfigureSoftDeleteEntity(entity);

            entity.HasIndex(e => e.Date);
            entity.HasIndex(e => e.PaymentCategoryId);
            entity.HasIndex(e => new { e.Date, e.PaymentCategoryId });
            entity.HasIndex(e => e.DescriptionNormalized);
            entity.HasIndex(e => e.IdempotencyKey)
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL");
        }

        private static void ConfigureIncomeEntity(EntityTypeBuilder<Income> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.DescriptionNormalized)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.Property(e => e.Date)
                .IsRequired();

            ConfigureAuditedEntity(entity);
            ConfigureSoftDeleteEntity(entity);

            entity.HasIndex(e => e.Date);
            entity.HasIndex(e => e.DescriptionNormalized);
            entity.HasIndex(e => e.IdempotencyKey)
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL");
        }

        private static void ConfigurePaymentCategoryEntity(EntityTypeBuilder<PaymentCategory> entity)
        {
            ConfigureContextEntity(entity);

            entity.Property(e => e.NameNormalized)
                .IsRequired()
                .HasMaxLength(50);

            entity.HasIndex(e => e.NameNormalized);
        }

        private static void ConfigureForecastExpenseEntity(EntityTypeBuilder<ForecastExpense> entity)
        {
            ConfigureForecastEntity(entity);
        }

        private static void ConfigureForecastIncomeEntity(EntityTypeBuilder<ForecastIncome> entity)
        {
            ConfigureForecastEntity(entity);
        }

        private static void ConfigureForecastRecurrenceRuleTypeEntity(EntityTypeBuilder<ForecastRecurrenceRuleType> entity)
        {
            ConfigureContextEntity(entity);
        }

        private static void ConfigureForecastOccurrenceStatusEntity(EntityTypeBuilder<ForecastOccurrenceStatus> entity)
        {
            ConfigureContextEntity(entity);
        }

        private static void ConfigureForecastOccurrenceEntity(EntityTypeBuilder<ForecastOccurrence> entity)
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.Property(e => e.ExpectedDate)
                .IsRequired();

            entity.Property(e => e.ForecastOccurrenceStatusId)
                .IsRequired()
                .HasDefaultValue(ForecastOccurrenceStatus.PendingId);

            entity.HasOne(e => e.PaymentCategory)
                .WithMany()
                .HasForeignKey(e => e.PaymentCategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Status)
                .WithMany()
                .HasForeignKey(e => e.ForecastOccurrenceStatusId)
                .OnDelete(DeleteBehavior.Restrict);

            ConfigureAuditedEntity(entity);

            entity.HasIndex(e => e.ExpectedDate);
            entity.HasIndex(e => e.ForecastDefinitionId);
            entity.HasIndex(e => e.ForecastOccurrenceStatusId);
            entity.HasIndex(e => e.PaymentCategoryId);
            entity.HasIndex(e => new { e.ForecastOccurrenceStatusId, e.ExpectedDate, e.IsIncome });

            // One occurrence per definition and date: protects against concurrent synchronizations
            // (API and reconciliation worker) inserting duplicates.
            entity.HasIndex(e => new { e.ForecastDefinitionId, e.IsIncome, e.ExpectedDate })
                .IsUnique();
        }

        private static void ConfigureAuditedEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
            where TEntity : BaseEntity
        {
            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.Property(e => e.CreatedById)
                .IsRequired()
                .HasDefaultValue(SystemUsers.SystemUserId);

            entity.Property(e => e.ModifiedAt)
                .IsRequired();

            entity.Property(e => e.ModifiedById)
                .IsRequired()
                .HasDefaultValue(SystemUsers.SystemUserId);

            ConfigureAuditRelations(entity);
        }

        private static void ConfigureContextEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
            where TEntity : BaseContextEntity
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.Code)
                .IsRequired()
                .HasMaxLength(5);

            ConfigureAuditedEntity(entity);

            entity.HasIndex(e => e.Code)
                .IsUnique();
        }

        private static void ConfigureForecastEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
            where TEntity : BaseForecast
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Amount)
                .HasPrecision(18, 2);

            entity.HasOne(e => e.ForecastRecurrenceRuleType)
                .WithMany()
                .HasForeignKey(e => e.ForecastRecurrenceRuleTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            ConfigureAuditedEntity(entity);
        }

        private static void ConfigureSoftDeleteEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
            where TEntity : SoftDeleteEntity
        {
            entity.Property(e => e.DeletedAt);
            entity.Property(e => e.DeletedBy);

            entity.HasIndex(e => e.DeletedAt);
            entity.HasQueryFilter(e => !e.IsDeleted);
        }

        private static void ConfigureAuditRelations<TEntity>(EntityTypeBuilder<TEntity> entity)
            where TEntity : BaseEntity
        {
            entity.HasOne(e => e.CreatedBy)
                .WithMany()
                .HasForeignKey(e => e.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ModifiedBy)
                .WithMany()
                .HasForeignKey(e => e.ModifiedById)
                .OnDelete(DeleteBehavior.Restrict);
        }

        public override int SaveChanges()
        {
            ApplyNormalizedFields();
            ApplyAuditFields();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            ApplyNormalizedFields();
            ApplyAuditFields();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void ApplyNormalizedFields()
        {
            foreach (var entry in ChangeTracker.Entries<Payment>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                    continue;

                entry.Entity.DescriptionNormalized = NormalizeForSearch(entry.Entity.Description);
            }

            foreach (var entry in ChangeTracker.Entries<Income>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                    continue;

                entry.Entity.DescriptionNormalized = NormalizeForSearch(entry.Entity.Description);
            }

            foreach (var entry in ChangeTracker.Entries<PaymentCategory>())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                    continue;

                entry.Entity.NameNormalized = NormalizeForSearch(entry.Entity.Name);
            }
        }

        private static string NormalizeForSearch(string value)
            => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToUpperInvariant();

        private void ApplyAuditFields()
        {
            var entries = ChangeTracker.Entries<BaseEntity>();
            var now = DateTime.UtcNow;
            var currentUser = GetCurrentUser();

            foreach (var entry in entries)
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedById = currentUser;
                    entry.Entity.ModifiedAt = now;
                    entry.Entity.ModifiedById = currentUser;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.ModifiedAt = now;
                    entry.Entity.ModifiedById = currentUser;

                    entry.Property(e => e.CreatedAt).IsModified = false;
                    entry.Property(e => e.CreatedById).IsModified = false;
                }

                if (entry.Entity is SoftDeleteEntity softDeleteEntity
                    && softDeleteEntity.IsDeleted && !softDeleteEntity.DeletedBy.HasValue)
                {
                    softDeleteEntity.DeletedAt = now;
                    softDeleteEntity.DeletedBy = currentUser;
                }
            }
        }

        /// <summary>
        /// Gets the current user identifier. Override this method to implement your own logic
        /// for retrieving the current user (e.g., from HttpContext, claims, etc.)
        /// </summary>
        protected Guid GetCurrentUser()
        {
            var currentUserClaim = _httpContextAccessor?.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(currentUserClaim, out var userId)
                ? userId
                : SystemUsers.SystemUserId;
        }
    }
}
