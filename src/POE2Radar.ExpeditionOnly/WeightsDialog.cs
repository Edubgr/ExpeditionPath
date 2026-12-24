using POE2Radar.Core.Game;
using System.Text.Json;

namespace POE2Radar.ExpeditionOnly;

internal static class WeightStorage
{
    private static string ProfilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ExpeditionPather", "loot_weights.json");

    public static ExpeditionWeightProfile Load()
    {
        try
        {
            if (File.Exists(ProfilePath))
            {
                var profile = JsonSerializer.Deserialize<ExpeditionWeightProfile>(File.ReadAllText(ProfilePath)) ?? ExpeditionWeightProfile.FubgunStyle();
                profile.RuneWeights = new(profile.RuneWeights ?? ExpeditionRunePriority.DefaultWeights(), StringComparer.OrdinalIgnoreCase);
                foreach (var (name, value) in ExpeditionRunePriority.DefaultWeights()) profile.RuneWeights.TryAdd(name,value);
                profile.BlockedRunes = new(profile.BlockedRunes ?? [], StringComparer.OrdinalIgnoreCase);
                return profile;
            }
        }
        catch { }
        return ExpeditionWeightProfile.FubgunStyle();
    }

    public static void Save(ExpeditionWeightProfile profile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath)!);
        var tmp = ProfilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, ProfilePath, overwrite: true);
    }
}

internal sealed class WeightsDialog : Form
{
    private sealed record Field(string Label, Func<ExpeditionWeightProfile, float> Get, Action<ExpeditionWeightProfile, float> Set, bool Whole = false);

    private static readonly Field[] Fields =
    [
        new("Runic Monster (mapa)", p => p.RunicMap, (p,v) => p.RunicMap=v),
        new("Runic Monster (logbook)", p => p.RunicLogbook, (p,v) => p.RunicLogbook=v),
        new("Monstro normal", p => p.NormalMonster, (p,v) => p.NormalMonster=v),
        new("Baú Currency (peso base)", p => p.CurrencyChest, (p,v) => p.CurrencyChest=v),
        new("Baú Currency dourado ×", p => p.GoldCurrencyChestMultiplier, (p,v) => p.GoldCurrencyChestMultiplier=v),
        new("Currency após últimos remnants ×", p => p.CurrencyTailMultiplier, (p,v) => p.CurrencyTailMultiplier=v),
        new("Baú League / Artifact", p => p.ArtifactChest, (p,v) => p.ArtifactChest=v),
        new("Baú Waystones / Maps", p => p.MapChest, (p,v) => p.MapChest=v),
        new("Baú Unique", p => p.UniqueChest, (p,v) => p.UniqueChest=v),
        new("Outros baús", p => p.OtherChest, (p,v) => p.OtherChest=v),
        new("Cave: Runic ×", p => p.CaveRunic, (p,v) => p.CaveRunic=(int)v, true),
        new("Cave: Artifact ×", p => p.CaveArtifact, (p,v) => p.CaveArtifact=(int)v, true),
        new("Boss: Runic ×", p => p.BossRunic, (p,v) => p.BossRunic=(int)v, true),
        new("Monólito: peso base", p => p.MonolithBase, (p,v) => p.MonolithBase=v),
        new("Monólito: peso por slot", p => p.SlotScore, (p,v) => p.SlotScore=v),
        new("Monólito: 7+ slots ao final", p => p.LateLargeScore, (p,v) => p.LateLargeScore=v),
    ];

    readonly List<NumericUpDown> targetControls = [];
    readonly Dictionary<string, (NumericUpDown Mult, NumericUpDown Inc)> bonusControls = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,(NumericUpDown Weight,CheckBox Block)> runeControls = new(StringComparer.OrdinalIgnoreCase);

    public ExpeditionWeightProfile Profile { get; private set; }

    public WeightsDialog(ExpeditionWeightProfile current)
    {
        Profile = current;
        Text = "Pesos da rota — Expedition";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new(720, 660);
        MinimumSize = new(560, 500);
        Font = new Font("Segoe UI", 10);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        layout.Controls.Add(new Label
        {
            Text = "Pesos são estimativas de prioridade, não previsão de lucro. Em modifiers, Increase 0,35 aumenta o score do loot afetado em 35%; não significa 35% mais currency. Raridade de monstros e de baús é separada. Currency após os últimos remnants começa em ×3.",
            AutoSize = true, MaximumSize = new(680,0), Margin = new Padding(4, 0, 4, 10)
        }, 0, 0);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        layout.Controls.Add(tabs, 0, 1);
        var targetTab = new TabPage("Target weights");
        var bonusTab = new TabPage("Remnant upside modifiers");
        var runeTab = new TabPage("Runas / evitar");
        tabs.TabPages.AddRange([targetTab, bonusTab, runeTab]);
        var targetTable = Table(targetTab, 2);
        targetTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75));
        targetTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        foreach (var field in Fields)
        {
            var n = Number(field.Whole ? 30 : 100, field.Whole ? 0 : 2);
            targetControls.Add(n);
            Add(targetTable, field.Label, n);
        }
        var bonusTable = Table(bonusTab, 3);
        bonusTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        bonusTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
        bonusTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
        Add(bonusTable, "Modificador", new Label { Text = "Multiplicador ×", AutoSize = true, Font = new Font(Font, FontStyle.Bold) },
            new Label { Text = "Increase +", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        foreach (var upside in ExpeditionPlanner.UpsideCatalog)
        {
            var mult = Number(10, 2);
            var inc = Number(10, 2);
            bonusControls[upside.Key] = (mult, inc);
            Add(bonusTable, upside.Label, mult, inc);
        }
        var runeTable = Table(runeTab,3);
        runeTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        runeTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        runeTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        Add(runeTable,"Runa",new Label {Text="Peso (+ / −)",AutoSize=true},new Label {Text="Bloquear",AutoSize=true});
        foreach (string rune in RuneMonolithCatalog.Instance.RuneNames)
        {
            var weight = Number(5000,1); weight.Minimum=-5000;
            var block = new CheckBox {AutoSize=true,Text="Não usar"};
            runeControls[rune]=(weight,block); Add(runeTable,rune,weight,block);
        }
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        var preset = new Button { Text = "Preset Fubgun / runas", AutoSize = true };
        var original = new Button { Text = "Pesos originais (loot)", AutoSize = true };
        var save = new Button { Text = "Aplicar", AutoSize = true };
        var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        buttons.Controls.AddRange([preset, original, save, cancel]);
        layout.Controls.Add(buttons, 0, 2);
        AcceptButton = save; CancelButton = cancel;
        preset.Click += (_, _) => Populate(ExpeditionWeightProfile.FubgunStyle());
        original.Click += (_, _) => Populate(ExpeditionWeightProfile.OriginalLoot());
        save.Click += (_, _) =>
        {
            var profile = new ExpeditionWeightProfile();
            for (int i = 0; i < Fields.Length; i++) Fields[i].Set(profile, (float)targetControls[i].Value);
            foreach (var (key, pair) in bonusControls)
                profile.Remnants[key] = new((float)pair.Mult.Value, (float)pair.Inc.Value);
            foreach (var (name,pair) in runeControls)
            {
                profile.RuneWeights[name]=(double)pair.Weight.Value;
                if (pair.Block.Checked) profile.BlockedRunes.Add(name);
            }
            Profile = profile;
            DialogResult = DialogResult.OK;
            Close();
        };
        Populate(current);
        DarkTheme.Apply(this);
    }

    static TableLayoutPanel Table(TabPage parent, int columns)
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        parent.Controls.Add(scroll);
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12), ColumnCount = columns, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
        scroll.Controls.Add(table);
        return table;
    }

    static NumericUpDown Number(int max, int places) =>
        new() { Minimum = 0, Maximum = max, DecimalPlaces = places, Increment = places == 0 ? 1m : .1m, Width = 105 };

    static void Add(TableLayoutPanel table, string label, params Control[] fields)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3,7,3,4) }, 0, row);
        for (int i = 0; i < fields.Length; i++) table.Controls.Add(fields[i], i + 1, row);
    }

    static void Assign(NumericUpDown control, float value) =>
        control.Value = float.IsFinite(value) ? (decimal)Math.Clamp(value, (float)control.Minimum, (float)control.Maximum) : control.Minimum;

    void Populate(ExpeditionWeightProfile profile)
    {
        for (int i = 0; i < Fields.Length; i++) Assign(targetControls[i], Fields[i].Get(profile));
        foreach (var (key, pair) in bonusControls)
        {
            var weight = profile.Remnant(key);
            Assign(pair.Mult, weight.Multiplier);
            Assign(pair.Inc, weight.Increase);
        }
        foreach (var (name,pair) in runeControls)
        {
            double weight = profile.RuneWeights?.GetValueOrDefault(name,1) ?? 1;
            pair.Weight.Value = double.IsFinite(weight) ? (decimal)Math.Clamp(weight,-5000,5000) : 0;
            pair.Block.Checked = profile.BlockedRunes?.Contains(name) == true;
        }
    }
}
