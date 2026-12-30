using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;

namespace ClipEx;

/// <summary>
/// Historia schowka. Na dysku wszystko jest szyfrowane kluczem konta Windows (DPAPI),
/// więc plików nie odczyta inny użytkownik ani inny komputer.
/// </summary>
public sealed class HistoryStore
{
    readonly string _index, _clips;
    readonly Dictionary<string, byte[]> _memory = []; // używane, gdy zapis na dysk jest wyłączony
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    List<Removed> _undo = [];

    sealed record Removed(ClipItem Item, int Index, byte[]? Data, byte[]? Thumb);
    sealed class Exported { public ClipItem Item { get; set; } = new(); public byte[] Data { get; set; } = []; public byte[]? Thumb { get; set; } }

    public List<ClipItem> Items { get; private set; } = [];
    public int Limit { get; set; }
    public bool Persist { get; private set; }
    public event Action? Changed;

    public HistoryStore(string dir, int limit, bool persist)
    {
        _index = Path.Combine(dir, "historia.dat");
        _clips = Path.Combine(dir, "wpisy");
        Limit = limit; Persist = persist;
        _timer.Tick += (_, _) => SaveNow();
        if (persist) Load();
    }

    static byte[] Protect(byte[] b) => ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser);
    static byte[] Unprotect(byte[] b) => ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser);

    void Load()
    {
        Directory.CreateDirectory(_clips);
        if (!File.Exists(_index)) return;
        try { Items = JsonSerializer.Deserialize<List<ClipItem>>(Unprotect(File.ReadAllBytes(_index))) ?? []; }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            File.Move(_index, _index + ".uszkodzony", true); // zostawiamy kopię, nie kasujemy danych
            return;
        }
        Items.RemoveAll(i => !File.Exists(PathOf(i.Id)));
        var known = Items.Select(i => i.Id).ToHashSet();
        foreach (var f in Directory.EnumerateFiles(_clips))
            if (!known.Contains(Path.GetFileNameWithoutExtension(f))) File.Delete(f);
    }

    string PathOf(string key) => Path.Combine(_clips, key.EndsWith(".mini") ? key : key + ".klip");

    void Write(string key, byte[] data)
    {
        if (Persist) File.WriteAllBytes(PathOf(key), Protect(data)); else _memory[key] = data;
    }

    byte[]? Read(string key)
    {
        if (!Persist) return _memory.GetValueOrDefault(key);
        try { return File.Exists(PathOf(key)) ? Unprotect(File.ReadAllBytes(PathOf(key))) : null; }
        catch (Exception e) when (e is IOException or CryptographicException) { return null; }
    }

    void Erase(string key)
    {
        _memory.Remove(key);
        try { File.Delete(PathOf(key)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public ClipPayload? GetPayload(ClipItem i) => Read(i.Id) is { } b ? ClipPayload.FromBytes(i.Kind, b) : null;
    public byte[]? GetThumb(ClipItem i) => Read(i.Id + ".mini");

    public static string HashOf(ClipKind kind, ClipPayload p) => Convert.ToHexString(SHA256.HashData(
        kind == ClipKind.Image ? p.Png! : Encoding.UTF8.GetBytes(kind + "\n" + (p.Text ?? string.Join('\n', p.Files ?? [])))));

    /// <summary>Dodaje wpis na górę. Powtórzona treść nie tworzy duplikatu – stary wpis wraca na górę.</summary>
    public void Add(ClipItem item, ClipPayload payload, byte[]? thumb)
    {
        item.Hash = HashOf(item.Kind, payload);
        if (Items.Find(i => i.Hash == item.Hash) is { } old)
        {
            item.Id = old.Id; item.Title ??= old.Title; item.Pinned |= old.Pinned;
            Items.Remove(old);
        }
        Write(item.Id, payload.ToBytes());
        if (thumb != null) Write(item.Id + ".mini", thumb);
        Items.Insert(0, item);
        Trim();
        Touched();
    }

    public void Trim()
    {
        int n = 0;
        var over = Items.Where(i => !i.Pinned && ++n > Limit).ToList();
        foreach (var i in over) { Items.Remove(i); Erase(i.Id); Erase(i.Id + ".mini"); }
        if (over.Count > 0) Touched();
    }

    public void MoveToTop(IEnumerable<ClipItem> items)
    {
        foreach (var i in items.Reverse()) if (Items.Remove(i)) Items.Insert(0, i);
        Touched();
    }

    public void TogglePin(IReadOnlyCollection<ClipItem> items)
    {
        bool pin = items.Any(i => !i.Pinned);
        foreach (var i in items) i.Pinned = pin;
        Touched();
    }

    public void Edit(ClipItem item, string? title, string? text)
    {
        item.Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        if (text != null)
        {
            var p = new ClipPayload { Text = text };
            item.Hash = HashOf(ClipKind.Text, p);
            item.Excerpt = Cut(text); item.Length = text.Length; item.Rich = false;
            Write(item.Id, p.ToBytes());
            foreach (var dup in Items.Where(i => i != item && i.Hash == item.Hash).ToList())
            { Items.Remove(dup); item.Pinned |= dup.Pinned; Erase(dup.Id); }
        }
        item.ResetFolded();
        Touched();
    }

    public static string Cut(string s) => s.Length > ClipItem.ExcerptLength ? s[..ClipItem.ExcerptLength] : s;

    public void Remove(IEnumerable<ClipItem> items)
    {
        var batch = items.Select(i => new Removed(i, Items.IndexOf(i), Read(i.Id), GetThumb(i))).Where(r => r.Index >= 0).OrderBy(r => r.Index).ToList();
        if (batch.Count == 0) return;
        _undo = batch;
        foreach (var r in batch) { Items.Remove(r.Item); Erase(r.Item.Id); Erase(r.Item.Id + ".mini"); }
        Touched();
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        foreach (var r in _undo)
        {
            if (r.Data == null || Items.Any(i => i.Hash == r.Item.Hash)) continue;
            Write(r.Item.Id, r.Data);
            if (r.Thumb != null) Write(r.Item.Id + ".mini", r.Thumb);
            Items.Insert(Math.Min(r.Index, Items.Count), r.Item);
        }
        _undo = [];
        Touched();
        return true;
    }

    /// <summary>Czyści historię, zostawiając wpisy stałe. Nieodwracalne – także pamięć cofania znika.</summary>
    public void Clear()
    {
        foreach (var i in Items.Where(i => !i.Pinned)) { Erase(i.Id); Erase(i.Id + ".mini"); }
        Items.RemoveAll(i => !i.Pinned);
        _undo = [];
        Touched();
    }

    public void SetPersist(bool on)
    {
        if (on == Persist) return;
        var all = Items.SelectMany(i => new[] { i.Id, i.Id + ".mini" }).Select(k => (Key: k, Data: Read(k))).Where(x => x.Data != null).ToList();
        if (on) Directory.CreateDirectory(_clips);
        Persist = on;
        foreach (var (k, d) in all) Write(k, d!);
        if (on) { _memory.Clear(); SaveNow(); }
        else
        {
            _timer.Stop();
            File.Delete(_index);
            if (Directory.Exists(_clips)) Directory.Delete(_clips, true);
        }
    }

    public void Export(string file) => File.WriteAllBytes(file, JsonSerializer.SerializeToUtf8Bytes(
        Items.Select(i => new Exported { Item = i, Data = Read(i.Id) ?? [], Thumb = GetThumb(i) }).Where(x => x.Data.Length > 0).ToList()));

    public int Import(string file)
    {
        var list = JsonSerializer.Deserialize<List<Exported>>(File.ReadAllBytes(file)) ?? [];
        // Najpierw sprawdzamy całość, żeby uszkodzony plik nie zostawił połowy wpisów.
        if (list.Any(x => x?.Item?.Excerpt == null || x.Data is not { Length: > 0 } || !Enum.IsDefined(x.Item.Kind))) throw new InvalidDataException();
        foreach (var x in Enumerable.Reverse(list))
        {
            x.Item.Id = Guid.NewGuid().ToString("N"); // identyfikator trafia do nazwy pliku, więc nie ufamy temu z importu
            Add(x.Item, ClipPayload.FromBytes(x.Item.Kind, x.Data), x.Thumb);
        }
        return list.Count;
    }

    void Touched()
    {
        if (Persist) { _timer.Stop(); _timer.Start(); }
        Changed?.Invoke();
    }

    public void SaveNow()
    {
        _timer.Stop();
        if (!Persist) return;
        File.WriteAllBytes(_index + ".tmp", Protect(JsonSerializer.SerializeToUtf8Bytes(Items)));
        File.Move(_index + ".tmp", _index, true);
    }
}
