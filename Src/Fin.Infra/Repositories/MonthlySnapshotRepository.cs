using Fin.Application.Interfaces.Repositories;
using Fin.Domain.Models;
using Fin.Infra.Data;
using Microsoft.EntityFrameworkCore;

namespace Fin.Infra.Repositories;

public class MonthlySnapshotRepository : BaseRepository, IMonthlySnapshotRepository
{
    public MonthlySnapshotRepository(ApiDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<MonthlySnapshot>> GetRangeAsync(
        string userId,
        string fromCompetence,
        string toCompetence,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.MonthlySnapshots
                .AsNoTracking()
                .Where(s => s.UserId == userId
                            && string.Compare(s.Competence, fromCompetence) >= 0
                            && string.Compare(s.Competence, toCompetence) <= 0)
                .OrderBy(s => s.Competence)
                .ToListAsync(ct));

    public async Task<MonthlySnapshot?> GetByCompetenceAsync(
        string userId,
        string competence,
        bool asNoTracking = true,
        CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var query = _context.MonthlySnapshots
                .Where(s => s.UserId == userId && s.Competence == competence);

            if (asNoTracking)
                query = query.AsNoTracking();

            return await query.FirstOrDefaultAsync(ct);
        });

    public async Task<bool> UpsertAsync(MonthlySnapshot snapshot, CancellationToken ct = default)
        => await ExecuteAsync(async () =>
        {
            var existing = await _context.MonthlySnapshots
                .FirstOrDefaultAsync(s => s.UserId == snapshot.UserId && s.Competence == snapshot.Competence, ct);

            if (existing is null)
            {
                await _context.MonthlySnapshots.AddAsync(snapshot, ct);
            }
            else
            {
                existing.UpdateMetrics(
                    snapshot.TotalCash,
                    snapshot.ReservedCash,
                    snapshot.CreditCardPassives,
                    snapshot.TotalIncome,
                    snapshot.TotalExpense,
                    snapshot.InvestmentsTotal,
                    snapshot.ActiveDebtsTotal,
                    snapshot.CalculatedAt);
                _context.MonthlySnapshots.Update(existing);
            }

            await _context.SaveChangesAsync(ct);
            return true;
        });

    public async Task<IReadOnlyList<string>> GetActiveUserIdsAsync(CancellationToken ct = default)
        => await ExecuteAsync(async () =>
            await _context.Usuarios
                .AsNoTracking()
                .Select(u => u.Id)
                .ToListAsync(ct));
}
