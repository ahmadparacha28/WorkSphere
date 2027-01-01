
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
        public DbSet<CompanySettings> CompanySettings { get; set; }
        public DbSet<WorkWeekSettings> WorkWeekSettings { get; set; }
        public DbSet<Holiday> Holidays { get; set; }

        // Employee Management
        public DbSet<Employee> Employees { get; set; }
        public DbSet<Department> Departments { get; set; }

        // Leave Management
        public DbSet<LeaveRequest> LeaveRequests { get; set; }

        // Notifications
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationPreference> NotificationPreferences { get; set; }
        public DbSet<NotificationOutboxMessage> NotificationOutboxMessages { get; set; }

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

        // Shift Scheduling & Workforce Management
        public DbSet<ShiftTemplate> ShiftTemplates { get; set; }
        public DbSet<ShiftAssignment> ShiftAssignments { get; set; }
        public DbSet<ShiftSwapRequest> ShiftSwapRequests { get; set; }
        public DbSet<ShiftChangeRequest> ShiftChangeRequests { get; set; }
        public DbSet<EmployeeAvailability> EmployeeAvailabilities { get; set; }
        public DbSet<OvertimeRecord> OvertimeRecords { get; set; }
        public DbSet<StaffingRequirement> StaffingRequirements { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<CompanySettings>(entity =>
            {
                entity.HasKey(settings => settings.Id);
                entity.Property(settings => settings.Id).ValueGeneratedNever();
                entity.Property(settings => settings.CompanyName).HasMaxLength(200).IsRequired();
                entity.Property(settings => settings.Description).HasMaxLength(1000);
                entity.Property(settings => settings.LogoFileName).HasMaxLength(260);
                entity.Property(settings => settings.OfficialEmail).HasMaxLength(320);
                entity.Property(settings => settings.PhoneNumber).HasMaxLength(50);
                entity.Property(settings => settings.Website).HasMaxLength(500);
                entity.Property(settings => settings.Address).HasMaxLength(500);
                entity.Property(settings => settings.City).HasMaxLength(100);
                entity.Property(settings => settings.StateOrProvince).HasMaxLength(100);
                entity.Property(settings => settings.PostalCode).HasMaxLength(20);
                entity.Property(settings => settings.Country).HasMaxLength(100);
                entity.Property(settings => settings.TimeZone).HasMaxLength(100);
                entity.Property(settings => settings.DefaultCurrency).HasMaxLength(10);
                entity.Property(settings => settings.DateFormat).HasMaxLength(30);
                entity.Property(settings => settings.TimeFormat).HasMaxLength(30);
                entity.Property(settings => settings.UpdatedByUserId).HasMaxLength(450);
                entity.Property(settings => settings.RowVersion).IsRowVersion();
                entity.HasIndex(settings => settings.CompanyName);
            });

            modelBuilder.Entity<WorkWeekSettings>(entity =>
            {
                entity.HasKey(settings => settings.Id);
                entity.Property(settings => settings.Id).ValueGeneratedNever();
                entity.Property(settings => settings.UpdatedByUserId).HasMaxLength(450);
                entity.Property(settings => settings.RowVersion).IsRowVersion();
            });

            modelBuilder.Entity<Holiday>(entity =>
            {
                entity.Property(holiday => holiday.Name).HasMaxLength(150).IsRequired();
                entity.Property(holiday => holiday.Description).HasMaxLength(1000);
                entity.Property(holiday => holiday.HolidayType).HasMaxLength(30).IsRequired();
                entity.Property(holiday => holiday.CreatedByUserId).HasMaxLength(450);
                entity.Property(holiday => holiday.UpdatedByUserId).HasMaxLength(450);
                entity.Property(holiday => holiday.RowVersion).IsRowVersion();
                entity.HasIndex(holiday => new { holiday.HolidayDate, holiday.DepartmentId });
                entity.HasIndex(holiday => holiday.IsRecurring);
                entity.HasOne(holiday => holiday.Department)
                    .WithMany()
                    .HasForeignKey(holiday => holiday.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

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

            modelBuilder.Entity<LeaveRequest>()
                .Property(leave => leave.RequestedWorkingDays)
                .HasPrecision(5, 2);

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

            modelBuilder.Entity<Notification>(entity =>
            {
                entity.Property(n => n.UserId).HasMaxLength(450).IsRequired();
                entity.Property(n => n.Category).HasMaxLength(40).IsRequired().HasDefaultValue(NotificationCategories.General);
                entity.Property(n => n.Priority).HasDefaultValue(NotificationPriority.Normal);
                entity.Property(n => n.RelatedEntityType).HasMaxLength(80);
                entity.Property(n => n.RelatedEntityId).HasMaxLength(100);
                entity.HasIndex(n => new { n.UserId, n.IsRead });
                entity.HasIndex(n => new { n.UserId, n.CreatedAt });
                entity.HasIndex(n => new { n.Category, n.CreatedAt });
                entity.HasIndex(n => n.CreatedAt);
            });

            modelBuilder.Entity<NotificationPreference>(entity =>
            {
                entity.Property(p => p.UserId).HasMaxLength(450).IsRequired();
                entity.Property(p => p.Category).HasMaxLength(40).IsRequired();
                entity.HasIndex(p => new { p.UserId, p.Category }).IsUnique();
            });

            modelBuilder.Entity<NotificationOutboxMessage>(entity =>
            {
                entity.Property(o => o.EventType).HasMaxLength(80).IsRequired();
                entity.Property(o => o.TargetType).HasMaxLength(20).IsRequired();
                entity.Property(o => o.TargetValue).HasMaxLength(450).IsRequired();
                entity.Property(o => o.LastError).HasMaxLength(1000);
                entity.HasIndex(o => new { o.ProcessedAt, o.Attempts, o.CreatedAt });
            });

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

            // =========================================
            // SHIFT SCHEDULING CONFIGURATION
            // =========================================

            modelBuilder.Entity<ShiftTemplate>(entity =>
            {
                entity.Property(t => t.Name).HasMaxLength(100).IsRequired();
                entity.Property(t => t.Description).HasMaxLength(500);
                entity.HasIndex(t => t.Name);
                entity.HasIndex(t => new { t.DepartmentId, t.IsActive });

                entity.HasOne(t => t.Department)
                    .WithMany()
                    .HasForeignKey(t => t.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ShiftAssignment>(entity =>
            {
                entity.Property(a => a.ShiftTemplateName).HasMaxLength(100);
                entity.Property(a => a.Notes).HasMaxLength(500);
                entity.Property(a => a.AssignedByUserId).HasMaxLength(450);
                entity.Property(a => a.OverrideReason).HasMaxLength(500);
                entity.Property(a => a.ConflictDetails).HasMaxLength(2000);
                entity.Property(a => a.RowVersion).IsRowVersion();

                entity.HasIndex(a => new { a.EmployeeId, a.ShiftDate });
                entity.HasIndex(a => new { a.DepartmentId, a.ShiftDate });
                entity.HasIndex(a => a.Status);
                entity.HasIndex(a => new { a.EmployeeId, a.ShiftTemplateId, a.ShiftDate })
                    .IsUnique()
                    .HasFilter("[ShiftTemplateId] IS NOT NULL AND [Status] <> 4");

                entity.HasOne(a => a.Employee)
                    .WithMany()
                    .HasForeignKey(a => a.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.ShiftTemplate)
                    .WithMany(t => t.Assignments)
                    .HasForeignKey(a => a.ShiftTemplateId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.Department)
                    .WithMany()
                    .HasForeignKey(a => a.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.AssignedByEmployee)
                    .WithMany()
                    .HasForeignKey(a => a.AssignedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ShiftSwapRequest>(entity =>
            {
                entity.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
                entity.Property(r => r.ReviewedByUserId).HasMaxLength(450);
                entity.Property(r => r.ReviewComments).HasMaxLength(1000);
                entity.Property(r => r.RowVersion).IsRowVersion();

                entity.HasIndex(r => new { r.Status, r.RequestDate });
                entity.HasIndex(r => r.RequestedByEmployeeId);
                entity.HasIndex(r => r.TargetEmployeeId);
                entity.HasIndex(r => r.OriginalShiftAssignmentId);

                entity.HasOne(r => r.RequestedByEmployee)
                    .WithMany()
                    .HasForeignKey(r => r.RequestedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.TargetEmployee)
                    .WithMany()
                    .HasForeignKey(r => r.TargetEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.OriginalShiftAssignment)
                    .WithMany()
                    .HasForeignKey(r => r.OriginalShiftAssignmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.ProposedShiftAssignment)
                    .WithMany()
                    .HasForeignKey(r => r.ProposedShiftAssignmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.ReviewedByEmployee)
                    .WithMany()
                    .HasForeignKey(r => r.ReviewedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ShiftChangeRequest>(entity =>
            {
                entity.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
                entity.Property(r => r.ReviewedByUserId).HasMaxLength(450);
                entity.Property(r => r.ReviewComments).HasMaxLength(1000);

                entity.HasIndex(r => new { r.EmployeeId, r.Status });
                entity.HasIndex(r => r.ShiftAssignmentId);

                entity.HasOne(r => r.Employee)
                    .WithMany()
                    .HasForeignKey(r => r.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.ShiftAssignment)
                    .WithMany()
                    .HasForeignKey(r => r.ShiftAssignmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.ReviewedByEmployee)
                    .WithMany()
                    .HasForeignKey(r => r.ReviewedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<EmployeeAvailability>(entity =>
            {
                entity.Property(a => a.Notes).HasMaxLength(500);
                entity.HasIndex(a => new { a.EmployeeId, a.DayOfWeek });
                entity.HasIndex(a => new { a.EmployeeId, a.SpecificDate });

                entity.HasOne(a => a.Employee)
                    .WithMany()
                    .HasForeignKey(a => a.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OvertimeRecord>(entity =>
            {
                entity.Property(o => o.RegularHours).HasPrecision(6, 2);
                entity.Property(o => o.OvertimeHours).HasPrecision(6, 2);
                entity.Property(o => o.ApprovedByUserId).HasMaxLength(450);
                entity.Property(o => o.ReviewComments).HasMaxLength(1000);
                entity.Property(o => o.Notes).HasMaxLength(500);

                entity.HasIndex(o => new { o.EmployeeId, o.ApprovalStatus });
                entity.HasIndex(o => o.ShiftAssignmentId);
                entity.HasIndex(o => o.AttendanceId)
                    .IsUnique()
                    .HasFilter("[AttendanceId] IS NOT NULL");

                entity.HasOne(o => o.Employee)
                    .WithMany()
                    .HasForeignKey(o => o.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(o => o.ShiftAssignment)
                    .WithMany()
                    .HasForeignKey(o => o.ShiftAssignmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(o => o.Attendance)
                    .WithMany()
                    .HasForeignKey(o => o.AttendanceId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(o => o.ApprovedByEmployee)
                    .WithMany()
                    .HasForeignKey(o => o.ApprovedByEmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<StaffingRequirement>(entity =>
            {
                entity.HasIndex(s => new { s.DepartmentId, s.ShiftTemplateId, s.IsActive });

                entity.HasOne(s => s.Department)
                    .WithMany()
                    .HasForeignKey(s => s.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(s => s.ShiftTemplate)
                    .WithMany(t => t.StaffingRequirements)
                    .HasForeignKey(s => s.ShiftTemplateId)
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
                    entry.Entity is not Notification &&
                    entry.Entity is not NotificationPreference &&
                    entry.Entity is not NotificationOutboxMessage &&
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

            if ((entry.Metadata.ClrType == typeof(ShiftSwapRequest) ||
                 entry.Metadata.ClrType == typeof(ShiftChangeRequest)) &&
                entry.Property("Status").IsModified)
            {
                var newStatus = entry.Property("Status").CurrentValue?.ToString();
                if (string.Equals(newStatus, nameof(ShiftRequestStatus.Approved), StringComparison.OrdinalIgnoreCase))
                    return "Approved";
                if (string.Equals(newStatus, nameof(ShiftRequestStatus.Rejected), StringComparison.OrdinalIgnoreCase))
                    return "Rejected";
                if (string.Equals(newStatus, nameof(ShiftRequestStatus.Cancelled), StringComparison.OrdinalIgnoreCase))
                    return "Cancelled";
            }

            if (entry.Metadata.ClrType == typeof(ShiftAssignment) &&
                entry.Property(nameof(ShiftAssignment.Status)).IsModified)
            {
                var newStatus = entry.Property(nameof(ShiftAssignment.Status)).CurrentValue?.ToString();
                if (string.Equals(newStatus, nameof(ShiftAssignmentStatus.Cancelled), StringComparison.OrdinalIgnoreCase))
                    return "Cancelled";
            }

            if (entry.Metadata.ClrType == typeof(OvertimeRecord) &&
                entry.Property(nameof(OvertimeRecord.ApprovalStatus)).IsModified)
            {
                var newStatus = entry.Property(nameof(OvertimeRecord.ApprovalStatus)).CurrentValue?.ToString();
                if (string.Equals(newStatus, nameof(OvertimeApprovalStatus.Approved), StringComparison.OrdinalIgnoreCase))
                    return "Approved";
                if (string.Equals(newStatus, nameof(OvertimeApprovalStatus.Rejected), StringComparison.OrdinalIgnoreCase))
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
                nameof(ShiftTemplate) => "Shift template",
                nameof(ShiftAssignment) => "Shift assignment",
                nameof(ShiftSwapRequest) => "Shift swap request",
                nameof(ShiftChangeRequest) => "Shift change request",
                nameof(EmployeeAvailability) => "Employee availability",
                nameof(OvertimeRecord) => "Overtime record",
                nameof(StaffingRequirement) => "Staffing requirement",
                nameof(Models.CompanySettings) => "Company profile",
                nameof(Models.WorkWeekSettings) => "Workweek settings",
                nameof(Holiday) => "Holiday",
                _ => entityName
            };

            var verb = action switch
            {
                "Created" => "created",
                "Updated" => "updated",
                "Deleted" => "deleted",
                "Approved" => "approved",
                "Rejected" => "rejected",
                "Cancelled" => "cancelled",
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
                nameof(ShiftTemplate) => [nameof(ShiftTemplate.Name), nameof(ShiftTemplate.StartTime), nameof(ShiftTemplate.EndTime), nameof(ShiftTemplate.BreakDurationMinutes), nameof(ShiftTemplate.IsOvernight), nameof(ShiftTemplate.IsActive), nameof(ShiftTemplate.DepartmentId)],
                nameof(ShiftAssignment) => [nameof(ShiftAssignment.EmployeeId), nameof(ShiftAssignment.DepartmentId), nameof(ShiftAssignment.ShiftTemplateId), nameof(ShiftAssignment.ShiftDate), nameof(ShiftAssignment.ScheduledStart), nameof(ShiftAssignment.ScheduledEnd), nameof(ShiftAssignment.BreakDurationMinutes), nameof(ShiftAssignment.Status), nameof(ShiftAssignment.OverrideReason)],
                nameof(ShiftSwapRequest) => [nameof(ShiftSwapRequest.RequestedByEmployeeId), nameof(ShiftSwapRequest.TargetEmployeeId), nameof(ShiftSwapRequest.OriginalShiftAssignmentId), nameof(ShiftSwapRequest.ProposedShiftAssignmentId), nameof(ShiftSwapRequest.Status), nameof(ShiftSwapRequest.TargetAccepted), nameof(ShiftSwapRequest.ReviewComments)],
                nameof(ShiftChangeRequest) => [nameof(ShiftChangeRequest.EmployeeId), nameof(ShiftChangeRequest.ShiftAssignmentId), nameof(ShiftChangeRequest.RequestedStart), nameof(ShiftChangeRequest.RequestedEnd), nameof(ShiftChangeRequest.Status), nameof(ShiftChangeRequest.ReviewComments)],
                nameof(EmployeeAvailability) => [nameof(EmployeeAvailability.EmployeeId), nameof(EmployeeAvailability.DayOfWeek), nameof(EmployeeAvailability.SpecificDate), nameof(EmployeeAvailability.AvailableFrom), nameof(EmployeeAvailability.AvailableUntil), nameof(EmployeeAvailability.IsAvailable), nameof(EmployeeAvailability.EffectiveFrom), nameof(EmployeeAvailability.EffectiveUntil)],
                nameof(OvertimeRecord) => [nameof(OvertimeRecord.EmployeeId), nameof(OvertimeRecord.ShiftAssignmentId), nameof(OvertimeRecord.AttendanceId), nameof(OvertimeRecord.RegularHours), nameof(OvertimeRecord.OvertimeHours), nameof(OvertimeRecord.ApprovalStatus), nameof(OvertimeRecord.ReviewComments)],
                nameof(StaffingRequirement) => [nameof(StaffingRequirement.DepartmentId), nameof(StaffingRequirement.ShiftTemplateId), nameof(StaffingRequirement.RequiredEmployeeCount), nameof(StaffingRequirement.EffectiveFrom), nameof(StaffingRequirement.EffectiveUntil), nameof(StaffingRequirement.IsActive)],
                nameof(Models.CompanySettings) => [nameof(Models.CompanySettings.CompanyName), nameof(Models.CompanySettings.Description), nameof(Models.CompanySettings.OfficialEmail), nameof(Models.CompanySettings.PhoneNumber), nameof(Models.CompanySettings.Website), nameof(Models.CompanySettings.Address), nameof(Models.CompanySettings.City), nameof(Models.CompanySettings.StateOrProvince), nameof(Models.CompanySettings.PostalCode), nameof(Models.CompanySettings.Country), nameof(Models.CompanySettings.TimeZone), nameof(Models.CompanySettings.DefaultCurrency), nameof(Models.CompanySettings.DateFormat), nameof(Models.CompanySettings.TimeFormat)],
                nameof(Models.WorkWeekSettings) => [nameof(Models.WorkWeekSettings.WorkingDaysMask)],
                nameof(Holiday) => [nameof(Holiday.Name), nameof(Holiday.Description), nameof(Holiday.HolidayDate), nameof(Holiday.HolidayType), nameof(Holiday.IsHalfDay), nameof(Holiday.IsRecurring), nameof(Holiday.DepartmentId)],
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
