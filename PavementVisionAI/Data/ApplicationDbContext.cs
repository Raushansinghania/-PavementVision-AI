using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Models;

namespace PavementVisionAI.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Road> Roads => Set<Road>();
    public DbSet<RoadImage> RoadImages => Set<RoadImage>();
    public DbSet<Inspection> Inspections => Set<Inspection>();
    public DbSet<PavementAssessment> PavementAssessments => Set<PavementAssessment>();
    public DbSet<DamageDetection> DamageDetections => Set<DamageDetection>();
    public DbSet<AssessmentReport> AssessmentReports => Set<AssessmentReport>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AssessmentSetting> AssessmentSettings => Set<AssessmentSetting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("ApplicationUsers");
            entity.HasIndex(u => u.Email);
        });

        builder.Entity<Road>(entity =>
        {
            entity.ToTable("Roads");
            entity.HasIndex(r => r.RoadCode).IsUnique();
            entity.HasIndex(r => new { r.City, r.State, r.RoadType });
            entity.HasIndex(r => r.IsDeleted);
            entity.HasQueryFilter(r => !r.IsDeleted);

            entity.HasOne(r => r.CreatedByUser)
                .WithMany(u => u.CreatedRoads)
                .HasForeignKey(r => r.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Inspection>(entity =>
        {
            entity.ToTable("Inspections");
            entity.HasIndex(i => i.InspectionCode).IsUnique();
            entity.HasIndex(i => new { i.RoadId, i.InspectionDate });
            entity.HasIndex(i => i.Status);
            entity.HasQueryFilter(i => !i.IsDeleted);

            entity.HasOne(i => i.Road)
                .WithMany(r => r.Inspections)
                .HasForeignKey(i => i.RoadId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Inspector)
                .WithMany(u => u.Inspections)
                .HasForeignKey(i => i.InspectorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RoadImage>(entity =>
        {
            entity.ToTable("RoadImages");
            entity.HasIndex(img => new { img.RoadId, img.UploadedAt });
            entity.HasIndex(img => img.ProcessingStatus);
            entity.HasQueryFilter(img => !img.IsDeleted);

            entity.HasOne(img => img.Road)
                .WithMany(r => r.RoadImages)
                .HasForeignKey(img => img.RoadId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(img => img.Inspection)
                .WithMany(i => i.RoadImages)
                .HasForeignKey(img => img.InspectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(img => img.UploadedByUser)
                .WithMany(u => u.UploadedImages)
                .HasForeignKey(img => img.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PavementAssessment>(entity =>
        {
            entity.ToTable("PavementAssessments");
            entity.HasIndex(a => new { a.RoadId, a.AssessedAt });
            entity.HasIndex(a => a.ConditionCategory);
            entity.HasIndex(a => a.OverallSeverity);
            entity.HasQueryFilter(a => !a.IsDeleted);

            entity.HasOne(a => a.Road)
                .WithMany(r => r.PavementAssessments)
                .HasForeignKey(a => a.RoadId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Inspection)
                .WithMany(i => i.PavementAssessments)
                .HasForeignKey(a => a.InspectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.RoadImage)
                .WithMany(img => img.PavementAssessments)
                .HasForeignKey(a => a.RoadImageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Inspector)
                .WithMany(u => u.AssessmentsConducted)
                .HasForeignKey(a => a.InspectorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.ReviewedByUser)
                .WithMany(u => u.AssessmentsReviewed)
                .HasForeignKey(a => a.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DamageDetection>(entity =>
        {
            entity.ToTable("DamageDetections");
            entity.HasIndex(d => new { d.PavementAssessmentId, d.Category });
            entity.HasQueryFilter(d => !d.PavementAssessment!.IsDeleted);

            entity.HasOne(d => d.PavementAssessment)
                .WithMany(a => a.DamageDetections)
                .HasForeignKey(d => d.PavementAssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AssessmentReport>(entity =>
        {
            entity.ToTable("AssessmentReports");
            entity.HasIndex(r => r.ReportCode).IsUnique();
            entity.HasIndex(r => r.GeneratedAt);
            entity.HasQueryFilter(r => !r.IsDeleted);

            entity.HasOne(r => r.Inspection)
                .WithMany(i => i.AssessmentReports)
                .HasForeignKey(r => r.InspectionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.PavementAssessment)
                .WithMany(a => a.AssessmentReports)
                .HasForeignKey(r => r.PavementAssessmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.GeneratedByUser)
                .WithMany(u => u.GeneratedReports)
                .HasForeignKey(r => r.GeneratedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasIndex(n => new { n.IsRead, n.CreatedAt });
            entity.HasIndex(n => n.TargetRole);
            entity.HasIndex(n => n.RoadId);
            entity.HasIndex(n => n.PavementAssessmentId);
            entity.HasIndex(n => n.RoadImageId);

            entity.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(n => n.Road)
                .WithMany()
                .HasForeignKey(n => n.RoadId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(n => n.PavementAssessment)
                .WithMany()
                .HasForeignKey(n => n.PavementAssessmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(n => n.RoadImage)
                .WithMany()
                .HasForeignKey(n => n.RoadImageId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasIndex(l => new { l.EntityName, l.CreatedAt });

            entity.HasOne(l => l.User)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AssessmentSetting>(entity =>
        {
            entity.ToTable("AssessmentSettings");
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = utcNow;
                entry.Entity.UpdatedAt = utcNow;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = utcNow;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ApplicationUser>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = utcNow;
                entry.Entity.UpdatedAt = utcNow;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = utcNow;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
