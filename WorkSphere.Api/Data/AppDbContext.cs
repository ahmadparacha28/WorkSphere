
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Data
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            IHttpContextAccessor httpContextAccessor)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public DbSet<AuditLog> AuditLogs { get; set; }

        // Employee Management
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Department> Departments { get; set; }

        // Leave Management
        public DbSet<LeaveRequest> LeaveRequests { get; set; }

        // Notifications
        public DbSet<Notification> Notifications { get; set; }

        // Attendance Management
        public DbSet<Attendance> Attendances { get; set; }

        // Payroll Management
        public DbSet<Payroll> Payrolls { get; set; }

        // Performance Management
        public DbSet<PerformanceReviewCycle> PerformanceReviewCycles { get; set; }
        public DbSet<PerformanceReview> PerformanceReviews { get; set; }

        // Recruitment Management
        public DbSet<JobVacancy> JobVacancies { get; set; }
        public DbSet<JobApplication> JobApplications { get; set; }
        public DbSet<JobInterview> JobInterviews { get; set; }

        // Employee Onboarding & Offboarding
        public DbSet<EmployeeOnboarding> EmployeeOnboardings { get; set; }
        public DbSet<OnboardingTask> OnboardingTasks { get; set; }
        public DbSet<EmployeeOffboarding> EmployeeOffboardings { get; set; }
        public DbSet<OffboardingTask> OffboardingTasks { get; set; }

        // Expense Management
        public DbSet<Expense> Expenses { get; set; }
        public DbSet<ExpenseCategory> ExpenseCategories { get; set; }
        public DbSet<ExpenseAttachment> ExpenseAttachments { get; set; }
        public DbSet<ExpenseApproval> ExpenseApprovals { get; set; }
        public DbSet<ExpensePayment> ExpensePayments { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(log => log.Id);
                entity.Property(log => log.UserId).HasMaxLength(450);
                entity.Property(log => log.UserName).HasMaxLength(256);
                entity.Property(log => log.UserRole).HasMaxLength(256);
                entity.Property(log => log.Action).HasMaxLength(80).IsRequired();
                entity.Property(log => log.EntityName).HasMaxLength(120).IsRequired();
                entity.Property(log => log.EntityId).HasMaxLength(128);
                entity.Property(log => log.Description).HasMaxLength(1000).IsRequired();
                entity.Property(log => log.IpAddress).HasMaxLength(45);
                entity.HasIndex(log => log.UserId);
                entity.HasIndex(log => log.Action);
                entity.HasIndex(log => log.EntityName);
                entity.HasIndex(log => log.CreatedAt);
            });

            // =========================================
            // APPLICATION USER CONFIGURATION
            // =========================================

            modelBuilder.Entity<ApplicationUser>()
                .HasOne<Employee>()
                .WithOne()
                .HasForeignKey<ApplicationUser>(u => u.EmployeeId);

            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => u.EmployeeId)
                .IsUnique();

            // =========================================
            // NOTIFICATION CONFIGURATION
            // =========================================

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead });

            modelBuilder.Entity<Notification>()
                .HasIndex(n => n.CreatedAt);

            // =========================================
            // ATTENDANCE CONFIGURATION
            // =========================================

            modelBuilder.Entity<Attendance>()
                .HasIndex(a => new { a.EmployeeId, a.Date })
                .IsUnique();

            modelBuilder.Entity<Attendance>()
                .HasOne(a => a.Employee)
                .WithMany()
                .HasForeignKey(a => a.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================
            // PAYROLL CONFIGURATION
            // =========================================

            modelBuilder.Entity<Payroll>()
                .HasIndex(p => new
                {
                    p.EmployeeId,
                    p.Month,
                    p.Year
                })
                .IsUnique();

            modelBuilder.Entity<Payroll>()
                .HasOne(p => p.Employee)
                .WithMany()
                .HasForeignKey(p => p.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.BasicSalary)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.Allowances)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.Bonus)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.Overtime)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.TaxDeduction)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.OtherDeductions)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.GrossSalary)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.TotalDeductions)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payroll>()
                .Property(p => p.NetSalary)
                .HasPrecision(18, 2);

            // =========================================
            // PERFORMANCE MANAGEMENT CONFIGURATION
            // =========================================

            modelBuilder.Entity<PerformanceReview>()
                .HasIndex(r => new
                {
                    r.EmployeeId,
                    r.PerformanceReviewCycleId
                })
                .IsUnique();

            modelBuilder.Entity<PerformanceReview>()
                .Property(r => r.OverallRating)
                .HasPrecision(4, 2);

            modelBuilder.Entity<PerformanceReview>()
                .HasOne(r => r.Employee)
                .WithMany()
                .HasForeignKey(r => r.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PerformanceReview>()
                .HasOne(r => r.PerformanceReviewCycle)
                .WithMany(c => c.Reviews)
                .HasForeignKey(r => r.PerformanceReviewCycleId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================================
            // RECRUITMENT MANAGEMENT CONFIGURATION
            // =========================================

            modelBuilder.Entity<JobApplication>()
                .HasOne(a => a.JobVacancy)
                .WithMany(v => v.Applications)
                .HasForeignKey(a => a.JobVacancyId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<JobInterview>()
                .HasOne(i => i.JobApplication)
                .WithMany(a => a.Interviews)
                .HasForeignKey(i => i.JobApplicationId)
                .OnDelete(DeleteBehavior.Cascade);

                // =========================================
            // ONBOARDING CONFIGURATION
            // =========================================

            modelBuilder.Entity<EmployeeOnboarding>()
                .HasOne(o => o.Employee)
                .WithMany()
                .HasForeignKey(o => o.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EmployeeOnboarding>()
                .HasIndex(o => o.EmployeeId);

            modelBuilder.Entity<OnboardingTask>()
                .HasOne(t => t.EmployeeOnboarding)
                .WithMany(o => o.Tasks)
                .HasForeignKey(t => t.EmployeeOnboardingId)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================
            // OFFBOARDING CONFIGURATION
            // =========================================

            modelBuilder.Entity<EmployeeOffboarding>()
                .HasOne(o => o.Employee)
                .WithMany()
                .HasForeignKey(o => o.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EmployeeOffboarding>()
                .HasIndex(o => o.EmployeeId);

            modelBuilder.Entity<OffboardingTask>()
                .HasOne(t => t.EmployeeOffboarding)
                .WithMany(o => o.Tasks)
                .HasForeignKey(t => t.EmployeeOffboardingId)
                .OnDelete(DeleteBehavior.Cascade);

            // =========================================
            // EXPENSE MANAGEMENT CONFIGURATION
            // =========================================

            modelBuilder.Entity<ExpenseCategory>(entity =>
            {
                entity.Property(category => category.Name).HasMaxLength(100).IsRequired();
                entity.Property(category => category.Description).HasMaxLength(500);
                entity.Property(category => category.MaximumAllowedAmount).HasPrecision(18, 2);
                entity.HasIndex(category => category.Name).IsUnique();
                entity.HasIndex(category => category.IsActive);
            });

            modelBuilder.Entity<ExpenseCategory>().HasData(
                new ExpenseCategory { Id = 1, Name = "Travel", Description = "Business travel costs", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 2, Name = "Transportation", Description = "Local and ground transportation", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 3, Name = "Accommodation", Description = "Hotels and lodging", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 4, Name = "Meals", Description = "Business and travel meals", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 5, Name = "Office Supplies", Description = "Office and stationery supplies", RequiresReceipt = false, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 6, Name = "Equipment", Description = "Business equipment purchases", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 7, Name = "Software and Subscriptions", Description = "Software and recurring subscriptions", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 8, Name = "Internet and Communication", Description = "Internet and communication costs", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 9, Name = "Training and Education", Description = "Professional training and education", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 10, Name = "Client Entertainment", Description = "Client-related entertainment", RequiresReceipt = true, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new ExpenseCategory { Id = 11, Name = "Miscellaneous", Description = "Other approved business expenses", RequiresReceipt = false, IsActive = true, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
            );

            modelBuilder.Entity<Expense>(entity =>
            {
                entity.Property(expense => expense.Amount).HasPrecision(18, 2);
                entity.Property(expense => expense.Currency).HasMaxLength(3).IsRequired();
                entity.Property(expense => expense.Description).HasMaxLength(1000).IsRequired();
                entity.Property(expense => expense.BusinessPurpose).HasMaxLength(1000).IsRequired();
                entity.Property(expense => expense.MerchantName).HasMaxLength(200).IsRequired();
                entity.Property(expense => expense.RejectionReason).HasMaxLength(2000);
                entity.HasIndex(expense => expense.EmployeeId);
                entity.HasIndex(expense => expense.CategoryId);
                entity.HasIndex(expense => expense.Status);
                entity.HasIndex(expense => expense.ExpenseDate);
                entity.HasIndex(expense => expense.SubmissionDate);

                entity.HasOne(expense => expense.Employee)
                    .WithMany()
                    .HasForeignKey(expense => expense.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(expense => expense.Category)
                    .WithMany(category => category.Expenses)
                    .HasForeignKey(expense => expense.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ExpenseAttachment>(entity =>
            {
                entity.Property(attachment => attachment.OriginalFileName).HasMaxLength(255).IsRequired();
                entity.Property(attachment => attachment.StoredFileName).HasMaxLength(255).IsRequired();
                entity.Property(attachment => attachment.FilePath).HasMaxLength(1024).IsRequired();
                entity.Property(attachment => attachment.ContentType).HasMaxLength(100).IsRequired();
                entity.HasIndex(attachment => attachment.ExpenseId);

                entity.HasOne(attachment => attachment.Expense)
                    .WithMany(expense => expense.Attachments)
                    .HasForeignKey(attachment => attachment.ExpenseId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ExpenseApproval>(entity =>
            {
                entity.Property(approval => approval.Comments).HasMaxLength(2000);
                entity.HasIndex(approval => new { approval.ExpenseId, approval.ApprovalLevel });
                entity.HasIndex(approval => approval.ReviewerEmployeeId);

                entity.HasOne(approval => approval.Expense)
                    .WithMany(expense => expense.Approvals)
                    .HasForeignKey(approval => approval.ExpenseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(approval => approval.ReviewerEmployee)
                    .WithMany()
                    .HasForeignKey(approval => approval.ReviewerEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ExpensePayment>(entity =>
            {
                entity.Property(payment => payment.AmountPaid).HasPrecision(18, 2);
                entity.Property(payment => payment.PaymentMethod).HasMaxLength(50).IsRequired();
                entity.Property(payment => payment.TransactionReference).HasMaxLength(200);
                entity.Property(payment => payment.PaymentNotes).HasMaxLength(2000);
                entity.HasIndex(payment => payment.ExpenseId);
                entity.HasIndex(payment => payment.PaymentDate);
                entity.HasIndex(payment => payment.ProcessedByEmployeeId);

                entity.HasOne(payment => payment.Expense)
                    .WithMany(expense => expense.Payments)
                    .HasForeignKey(payment => payment.ExpenseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(payment => payment.ProcessedByEmployee)
                    .WithMany()
                    .HasForeignKey(payment => payment.ProcessedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }

        public override int SaveChanges()
        {
            return SaveChangesWithAudit(true);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            return SaveChangesWithAudit(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return SaveChangesWithAuditAsync(true, cancellationToken);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            return SaveChangesWithAuditAsync(
                acceptAllChangesOnSuccess, cancellationToken);
        }

        private int SaveChangesWithAudit(bool acceptAllChangesOnSuccess)
        {
            var pendingAudits = CreatePendingAudits();
            if (pendingAudits.Count == 0)
                return base.SaveChanges(acceptAllChangesOnSuccess);

            AddAuditLogs(pendingAudits);
            IDbContextTransaction? transaction = null;
            if (Database.CurrentTransaction == null)
                transaction = Database.BeginTransaction();

            try
            {
                var result = base.SaveChanges(acceptAllChangesOnSuccess);
                if (acceptAllChangesOnSuccess && SetGeneratedEntityIds(pendingAudits))
                    base.SaveChanges(acceptAllChangesOnSuccess);

                transaction?.Commit();
                return result;
            }
            catch
            {
                transaction?.Rollback();
                throw;
            }
            finally
            {
                transaction?.Dispose();
            }
        }

        private async Task<int> SaveChangesWithAuditAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken)
        {
            var pendingAudits = CreatePendingAudits();
            if (pendingAudits.Count == 0)
            {
                return await base.SaveChangesAsync(
                    acceptAllChangesOnSuccess, cancellationToken);
            }

            AddAuditLogs(pendingAudits);
            IDbContextTransaction? transaction = null;
            if (Database.CurrentTransaction == null)
            {
                transaction = await Database.BeginTransactionAsync(
                    cancellationToken);
            }

            try
            {
                var result = await base.SaveChangesAsync(
                    acceptAllChangesOnSuccess, cancellationToken);
                if (acceptAllChangesOnSuccess && SetGeneratedEntityIds(pendingAudits))
                {
                    await base.SaveChangesAsync(
                        acceptAllChangesOnSuccess, cancellationToken);
                }

                if (transaction != null)
                    await transaction.CommitAsync(cancellationToken);

                return result;
            }
            catch
            {
                if (transaction != null)
                    await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
            }
        }

        private List<PendingAudit> CreatePendingAudits()
        {
            ChangeTracker.DetectChanges();

            return ChangeTracker.Entries()
                .Where(entry =>
                    entry.Entity is not AuditLog &&
                    entry.Entity is not ApplicationUser &&
                    entry.Metadata.ClrType.Namespace == typeof(Employee).Namespace &&
                    entry.State is EntityState.Added
                        or EntityState.Modified
                        or EntityState.Deleted)
                .Select(CreatePendingAudit)
                .ToList();
        }

        private PendingAudit CreatePendingAudit(EntityEntry entry)
        {
            var entityName = entry.Metadata.ClrType.Name;
            var action = GetAction(entry);
            var oldValues = entry.State is EntityState.Modified or EntityState.Deleted
                ? SerializeSafeValues(entry, useOriginalValues: true)
                : null;
            var newValues = entry.State is EntityState.Added or EntityState.Modified
                ? SerializeSafeValues(entry, useOriginalValues: false)
                : null;
            var user = _httpContextAccessor.HttpContext?.User;
            var roles = user?.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value)
                .Distinct(StringComparer.Ordinal)
                .ToArray() ?? [];
            var username = user?.Identity?.IsAuthenticated == true
                ? user.FindFirst(ClaimTypes.Name)?.Value ?? user.Identity.Name
                : null;
            var ipAddress = _httpContextAccessor.HttpContext?
                .Connection.RemoteIpAddress?.ToString();

            var log = new AuditLog
            {
                UserId = Limit(user?.FindFirst(ClaimTypes.NameIdentifier)?.Value, 450),
                UserName = Limit(username, 256),
                UserRole = Limit(string.Join(", ", roles), 256),
                Action = action,
                EntityName = entityName,
                EntityId = GetEntityId(entry),
                Description = GetDescription(entityName, action),
                OldValues = oldValues,
                NewValues = newValues,
                IpAddress = Limit(ipAddress, 45),
                CreatedAt = DateTimeOffset.UtcNow
            };

            return new PendingAudit(entry, log, entry.State);
        }

        private static string GetAction(EntityEntry entry)
        {
            if (entry.State == EntityState.Added)
                return "Created";
            if (entry.State == EntityState.Deleted)
                return "Deleted";

            if (entry.Metadata.ClrType == typeof(LeaveRequest) &&
                entry.Property(nameof(LeaveRequest.Status)).IsModified)
            {
                var newStatus = entry.Property(nameof(LeaveRequest.Status))
                    .CurrentValue?.ToString();
                if (string.Equals(newStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                    return "Approved";
                if (string.Equals(newStatus, "Rejected", StringComparison.OrdinalIgnoreCase))
                    return "Rejected";
            }

            return "Updated";
        }

        private static string GetDescription(string entityName, string action)
        {
            var subject = entityName switch
            {
                nameof(Employee) => "Employee",
                nameof(Department) => "Department",
                nameof(LeaveRequest) => "Leave request",
                nameof(Attendance) => "Attendance",
                nameof(Payroll) => "Payroll",
                nameof(PerformanceReview) => "Performance review",
                nameof(PerformanceReviewCycle) => "Performance review cycle",
                nameof(JobVacancy) => "Job vacancy",
                nameof(JobApplication) => "Job application",
                nameof(JobInterview) => "Job interview",
                nameof(EmployeeOnboarding) => "Employee onboarding",
                nameof(OnboardingTask) => "Onboarding task",
                nameof(EmployeeOffboarding) => "Employee offboarding",
                nameof(OffboardingTask) => "Offboarding task",
                nameof(Expense) => "Expense",
                nameof(ExpenseCategory) => "Expense category",
                nameof(ExpenseAttachment) => "Expense attachment",
                nameof(ExpenseApproval) => "Expense approval",
                nameof(ExpensePayment) => "Expense payment",
                _ => entityName
            };

            var verb = action switch
            {
                "Created" => "created",
                "Updated" => "updated",
                "Deleted" => "deleted",
                "Approved" => "approved",
                "Rejected" => "rejected",
                _ => action.ToLowerInvariant()
            };

            return $"{subject} {verb}.";
        }

        private static string? SerializeSafeValues(
            EntityEntry entry,
            bool useOriginalValues)
        {
            var safeProperties = GetSafeProperties(entry.Metadata.ClrType.Name);
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);

            foreach (var property in entry.Properties)
            {
                if (!safeProperties.Contains(property.Metadata.Name) ||
                    property.Metadata.IsPrimaryKey() ||
                    (entry.State == EntityState.Modified && !property.IsModified))
                {
                    continue;
                }

                var value = useOriginalValues
                    ? property.OriginalValue
                    : property.CurrentValue;

                values[property.Metadata.Name] = value is Enum enumValue
                    ? enumValue.ToString()
                    : value;
            }

            return values.Count == 0 ? null : JsonSerializer.Serialize(values);
        }

        private static HashSet<string> GetSafeProperties(string entityName)
        {
            string[] properties = entityName switch
            {
                nameof(Employee) => [nameof(Employee.Position), nameof(Employee.DepartmentId)],
                nameof(Department) => [nameof(Department.Name)],
                nameof(LeaveRequest) => [nameof(LeaveRequest.Status)],
                nameof(Attendance) => [nameof(Attendance.Status)],
                nameof(Payroll) => [nameof(Payroll.Month), nameof(Payroll.Year), nameof(Payroll.Status)],
                nameof(PerformanceReview) => [nameof(PerformanceReview.Status)],
                nameof(PerformanceReviewCycle) => [nameof(PerformanceReviewCycle.Name), nameof(PerformanceReviewCycle.Status)],
                nameof(JobVacancy) => [nameof(JobVacancy.Title), nameof(JobVacancy.EmploymentType), nameof(JobVacancy.Status)],
                nameof(JobApplication) => [nameof(JobApplication.Status)],
                nameof(JobInterview) => [nameof(JobInterview.Status)],
                nameof(EmployeeOnboarding) => [nameof(EmployeeOnboarding.Status)],
                nameof(OnboardingTask) => [nameof(OnboardingTask.Status)],
                nameof(EmployeeOffboarding) => [nameof(EmployeeOffboarding.Status)],
                nameof(OffboardingTask) => [nameof(OffboardingTask.Status)],
                nameof(Expense) => [nameof(Expense.Status), nameof(Expense.Amount), nameof(Expense.CategoryId), nameof(Expense.ExpenseDate)],
                nameof(ExpenseCategory) => [nameof(ExpenseCategory.Name), nameof(ExpenseCategory.IsActive), nameof(ExpenseCategory.MaximumAllowedAmount)],
                nameof(ExpenseAttachment) => [nameof(ExpenseAttachment.OriginalFileName), nameof(ExpenseAttachment.ContentType)],
                nameof(ExpenseApproval) => [nameof(ExpenseApproval.Decision), nameof(ExpenseApproval.Comments)],
                nameof(ExpensePayment) => [nameof(ExpensePayment.AmountPaid), nameof(ExpensePayment.PaymentMethod), nameof(ExpensePayment.TransactionReference)],
                _ => []
            };

            return new HashSet<string>(properties, StringComparer.Ordinal);
        }

        private static string? GetEntityId(EntityEntry entry)
        {
            var key = entry.Metadata.FindPrimaryKey();
            if (key == null)
                return null;

            var values = key.Properties
                .Select(property => entry.Property(property.Name).CurrentValue)
                .ToArray();

            if (values.Length != 1)
            {
                return null;
            }

            var value = values[0];
            if (value == null || IsDefaultKey(value))
                return null;

            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool IsDefaultKey(object value)
        {
            return value switch
            {
                string text => string.IsNullOrEmpty(text),
                int number => number == 0,
                long number => number == 0,
                Guid guid => guid == Guid.Empty,
                _ => false
            };
        }

        private static bool SetGeneratedEntityIds(
            IEnumerable<PendingAudit> pendingAudits)
        {
            var changed = false;
            foreach (var pending in pendingAudits)
            {
                if (pending.State != EntityState.Added)
                    continue;

                var entityId = GetEntityId(pending.Entry);
                if (entityId == null || entityId == pending.Log.EntityId)
                    continue;

                pending.Log.EntityId = entityId;
                changed = true;
            }

            return changed;
        }

        private void AddAuditLogs(IEnumerable<PendingAudit> pendingAudits)
        {
            foreach (var pending in pendingAudits)
                AuditLogs.Add(pending.Log);
        }

        private static string? Limit(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
                return value;

            return value[..maxLength];
        }

        private sealed record PendingAudit(
            EntityEntry Entry,
            AuditLog Log,
            EntityState State);
    }
}
