using Microsoft.EntityFrameworkCore;
namespace Daqeeqa.Infrastructure.Persistence;
// Business entities and mappings are introduced in FND-04.
public sealed class DaqeeqaDbContext(DbContextOptions<DaqeeqaDbContext> options) : DbContext(options);
