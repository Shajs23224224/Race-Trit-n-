using Microsoft.Data.Sqlite;

namespace Triton;

public sealed class Profile
{
    public int AccountId;
    public string Name = "";
    public int Stage;          // 0 = sin raza, 1..3
    public int Level = 1;
    public long Xp;
    public int Points;
    public int Power;          // +2 % daño por punto
    public int Tide;           // -1 % espera por punto (máx. 40 %)
    public int Depth;          // +1 % duración de Tibunado (máx. 50 %)
    public bool ShellDelivered;
    public bool Dirty;

    public long XpToNext(Config c) => (long)(c.XpBase * Math.Pow(Level, 1.5));

    public int AddXp(long amount, Config c)
    {
        if (amount <= 0 || Level >= c.NivelMaximo) return 0;
        Xp += amount;
        int gained = 0;
        while (Level < c.NivelMaximo && Xp >= XpToNext(c))
        {
            Xp -= XpToNext(c);
            Level++;
            Points++;
            gained++;
        }
        Dirty = true;
        return gained;
    }
}

public sealed class ProfileStore : IDisposable
{
    // Nunca modificar una migración publicada: añadir otra al final.
    private static readonly string[] Migrations =
    {
        @"CREATE TABLE players(
            account_id INTEGER PRIMARY KEY, name TEXT NOT NULL,
            stage INTEGER NOT NULL DEFAULT 0, level INTEGER NOT NULL DEFAULT 1,
            xp INTEGER NOT NULL DEFAULT 0, points INTEGER NOT NULL DEFAULT 0,
            power INTEGER NOT NULL DEFAULT 0, tide INTEGER NOT NULL DEFAULT 0,
            depth INTEGER NOT NULL DEFAULT 0);",
        "ALTER TABLE players ADD COLUMN shell INTEGER NOT NULL DEFAULT 0;"
    };

    private readonly object _sync = new();
    private readonly SqliteConnection _db;
    private readonly Dictionary<int, Profile> _cache = new();

    public ProfileStore(string path)
    {
        _db = new SqliteConnection("Data Source=" + path);
        _db.Open();
        Migrate();
    }

    private void Migrate()
    {
        using var read = _db.CreateCommand();
        read.CommandText = "PRAGMA user_version";
        int version = Convert.ToInt32(read.ExecuteScalar());
        for (int v = version; v < Migrations.Length; v++)
        {
            using var tx = _db.BeginTransaction();
            using var cmd = _db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = Migrations[v] + $" PRAGMA user_version = {v + 1};";
            cmd.ExecuteNonQuery();
            tx.Commit();
        }
    }

    public Profile Get(int accountId, string name)
    {
        lock (_sync)
        {
            if (_cache.TryGetValue(accountId, out var cached)) return cached;
            var p = new Profile { AccountId = accountId, Name = name };
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT stage,level,xp,points,power,tide,depth,shell FROM players WHERE account_id=$id";
            cmd.Parameters.AddWithValue("$id", accountId);
            using (var r = cmd.ExecuteReader())
            {
                if (r.Read())
                {
                    p.Stage = Math.Clamp(r.GetInt32(0), 0, 3);
                    p.Level = Math.Max(1, r.GetInt32(1));
                    p.Xp = r.GetInt64(2);
                    p.Points = r.GetInt32(3);
                    p.Power = r.GetInt32(4);
                    p.Tide = r.GetInt32(5);
                    p.Depth = r.GetInt32(6);
                    p.ShellDelivered = r.GetInt32(7) != 0;
                }
            }
            _cache[accountId] = p;
            return p;
        }
    }

    public void Save(Profile p)
    {
        lock (_sync)
        {
            using var tx = _db.BeginTransaction();
            Upsert(p, tx);
            tx.Commit();
            p.Dirty = false;
        }
    }

    public void Flush()
    {
        lock (_sync)
        {
            var dirty = _cache.Values.Where(p => p.Dirty).ToList();
            if (dirty.Count == 0) return;
            using var tx = _db.BeginTransaction();
            foreach (var p in dirty) Upsert(p, tx);
            tx.Commit();
            foreach (var p in dirty) p.Dirty = false;
        }
    }

    public void Delete(int accountId)
    {
        lock (_sync)
        {
            _cache.Remove(accountId);
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM players WHERE account_id=$id";
            cmd.Parameters.AddWithValue("$id", accountId);
            cmd.ExecuteNonQuery();
        }
    }

    private void Upsert(Profile p, SqliteTransaction tx)
    {
        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO players(account_id,name,stage,level,xp,points,power,tide,depth,shell)
            VALUES($id,$n,$s,$l,$x,$pt,$pw,$ti,$de,$sh)
            ON CONFLICT(account_id) DO UPDATE SET name=$n,stage=$s,level=$l,xp=$x,points=$pt,
            power=$pw,tide=$ti,depth=$de,shell=$sh";
        cmd.Parameters.AddWithValue("$id", p.AccountId);
        cmd.Parameters.AddWithValue("$n", p.Name ?? "");
        cmd.Parameters.AddWithValue("$s", p.Stage);
        cmd.Parameters.AddWithValue("$l", p.Level);
        cmd.Parameters.AddWithValue("$x", p.Xp);
        cmd.Parameters.AddWithValue("$pt", p.Points);
        cmd.Parameters.AddWithValue("$pw", p.Power);
        cmd.Parameters.AddWithValue("$ti", p.Tide);
        cmd.Parameters.AddWithValue("$de", p.Depth);
        cmd.Parameters.AddWithValue("$sh", p.ShellDelivered ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public void Dispose()
    {
        Flush();
        _db.Dispose();
    }
}
