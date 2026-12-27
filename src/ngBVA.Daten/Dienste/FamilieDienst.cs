using Microsoft.EntityFrameworkCore;

namespace ngBVA.Daten.Dienste;

public class FamilieDienst(BvaDbContext db)
{
    /// <summary>Die Familie selbst und alle untergeordneten Familien.</summary>
    public async Task<HashSet<int>> MitUntergeordnetenAsync(int familieId, CancellationToken ct = default)
    {
        var kinder = (await db.Familien.Where(f => f.ParentId != null).Select(f => new { f.Id, f.ParentId }).ToListAsync(ct))
            .ToLookup(f => f.ParentId!.Value, f => f.Id);
        var ergebnis = new HashSet<int>();
        var offen = new Stack<int>([familieId]);
        while (offen.TryPop(out var id))
            if (ergebnis.Add(id))
                foreach (var kind in kinder[id])
                    offen.Push(kind);
        return ergebnis;
    }

    public async Task ParentPruefenAsync(int familieId, int? parentId, CancellationToken ct = default)
    {
        if (parentId is { } parent && (await MitUntergeordnetenAsync(familieId, ct)).Contains(parent))
            throw new RegelverletzungException("Eine Familie kann nicht unter sich selbst eingeordnet werden.");
    }
}
