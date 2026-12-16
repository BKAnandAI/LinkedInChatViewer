using LinkedInChat.Domain;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<LinkedInAccount> Accounts => Set<LinkedInAccount>();
    public DbSet<Chat> Chats => Set<Chat>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var b = modelBuilder;
        b.Entity<LinkedInAccount>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId);
        });

        b.Entity<Chat>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<LinkedInAccount>().WithMany().HasForeignKey(x => x.AccountId);
            // Chat list: one account's chats, newest first. Also serves the AccountId foreign key.
            e.HasIndex(x => new { x.AccountId, x.LastMessageAt }).IsDescending(false, true);
            e.HasIndex(x => x.CustomerProviderId);
        });

        // No foreign key from Chats: a chat is stored before its customer's profile is fetched.
        b.Entity<Customer>(e =>
        {
            e.HasKey(x => x.ProviderId);
            e.HasIndex(x => x.ProfileSyncedAt);
            e.HasIndex(x => new { x.ProfileAccountId, x.ProfileSyncedAt });
        });

        b.Entity<Message>(e =>
        {
            e.HasKey(x => x.Id);   // Unipile message id: duplicates are impossible
            e.HasOne<Chat>().WithMany().HasForeignKey(x => x.ChatId);
            e.HasIndex(x => new { x.ChatId, x.SentAt });
            e.HasIndex(x => new { x.IsSender, x.SentAt });
        });
    }
}
