using LinkedInChat.Domain;
using Microsoft.EntityFrameworkCore;

namespace LinkedInChat.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<LinkedInAccount> Accounts => Set<LinkedInAccount>();
    public DbSet<Chat> Chats => Set<Chat>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<LinkedInAccount>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId);
        });

        b.Entity<Chat>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<LinkedInAccount>().WithMany().HasForeignKey(x => x.AccountId);
            e.HasIndex(x => x.AccountId);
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
