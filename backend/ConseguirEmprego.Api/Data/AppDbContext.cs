using ConseguirEmprego.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ConseguirEmprego.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Vaga> Vagas => Set<Vaga>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var vaga = modelBuilder.Entity<Vaga>();
        vaga.HasIndex(v => new { v.Fonte, v.IdExterno }).IsUnique();
        vaga.HasIndex(v => v.Pontuacao);
        vaga.Property(v => v.Titulo).HasMaxLength(500);
        vaga.Property(v => v.Empresa).HasMaxLength(300);
    }
}
