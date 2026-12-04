using Microsoft.EntityFrameworkCore;

namespace LogAuth.Client.Data;

/// <summary>
/// Entity Framework Core DbContext for the SSO authentication database.
/// Manages users, OAuth accounts, and sessions in PostgreSQL.
/// </summary>
public class AuthDbContext : DbContext
{
    /// <summary>
    /// Users table - email is the primary unique identifier.
    /// </summary>
    public DbSet<User> Users { get; set; }

    /// <summary>
    /// OAuth accounts table - links Google/Facebook accounts to users.
    /// </summary>
    public DbSet<OAuthAccount> OAuthAccounts { get; set; }

    /// <summary>
    /// Sessions table - stores active session tokens for validation and revocation.
    /// </summary>
    public DbSet<Session> Sessions { get; set; }

    /// <summary>
    /// Passkeys table - stores 6-digit passkeys for email-based authentication.
    /// </summary>
    public DbSet<Passkey> Passkeys { get; set; }

    public DbSet<AuthAuditLog> AuditLogs { get; set; }

    public DbSet<AuthErrorLog> ErrorLogs { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthDbContext"/> class.
    /// </summary>
    /// <param name="options">The DbContext options.</param>
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options)
    {
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Users table configuration
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.Role);
            entity.HasIndex(e => e.EmailVerificationToken);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.Role).HasDefaultValue("user");
        });

        // OAuth accounts table configuration
        modelBuilder.Entity<OAuthAccount>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Provider, e.ProviderAccountId }).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.User)
                .WithMany(u => u.OAuthAccounts)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Passkeys table configuration
        modelBuilder.Entity<Passkey>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.Code);
            entity.HasIndex(e => e.ExpiresAt);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Code).HasMaxLength(6).IsRequired();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Sessions table configuration
        modelBuilder.Entity<Session>(entity =>
        {
            entity.HasKey(e => e.Token);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.ExpiresAt);
            entity.Property(e => e.ExpiresAt).HasDefaultValueSql("CURRENT_TIMESTAMP + INTERVAL '7 days'");

            entity.HasOne(e => e.User)
                .WithMany(u => u.Sessions)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuthAuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OccurredAt);
            entity.HasIndex(e => new { e.UserId, e.OccurredAt });
            entity.Property(e => e.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<AuthErrorLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OccurredAt);
            entity.HasIndex(e => new { e.UserId, e.OccurredAt });
            entity.Property(e => e.Id).ValueGeneratedNever();
        });
    }
}