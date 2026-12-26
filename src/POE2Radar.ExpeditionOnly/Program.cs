using POE2Radar.Core;
using POE2Radar.Core.Game;
using POE2Radar.Core.Pathfinding;
using POE2Radar.ExpeditionOnly.Pricing;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using Vec = System.Numerics.Vector2;

namespace POE2Radar.ExpeditionOnly;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (UpdateInstaller.TryHandle(args)) return;
        using var instance = new Mutex(true, @"Local\ExpeditionPather.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("O Expedition Pather já está aberto. Use a janela existente para evitar duas rotas.", "Expedition Pather");
            return;
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PlannerWindow());
    }
}

internal sealed class PlannerWindow : Form
{
    readonly System.Windows.Forms.Timer updateTimer = new() { Interval = 60 * 60 * 1000 };
    readonly CancellationTokenSource updateCancellation = new();
    readonly Button updateButton = new() { Text = "Verificar atualização", AutoSize = true };
    readonly Label updateStatus = new() { Text = "Atualizações automáticas: GitHub", AutoSize = true };
    bool checkingUpdate;
    string? stagedUpdate;
    string? stagedDigest;
    readonly System.Windows.Forms.Timer scanTimer = new() { Interval = 700 };
    readonly System.Windows.Forms.Timer drawTimer = new() { Interval = 16 };
    readonly MapVisibilityStabilizer mapVisibility = new();
    long nextCombinationRead;
    readonly OverlayFrameLifetime routeFrame = new();
    long nextOverlayRaise;
    readonly RouteOverlay overlay = new();
    readonly CombinationOverlay combinationOverlay = new();
    readonly WorldRouteOverlay worldOverlay = new();
    readonly CheckBox showWorldRoute = new() { Text = "Rota no cenário", Checked = true, AutoSize = true };
    readonly CheckBox detailedOverlay = new() { Text = "Overlay detalhado", AutoSize = true };
    readonly CheckBox advancedSettings = new() { Text = "Configurações", AutoSize = true };
    readonly CheckBox showRouteDetails = new() { Text = "Detalhes da rota", AutoSize = true };
    readonly Label worldStatus = new() { AutoSize = true };
    readonly Label combinationStatus = new() { AutoSize = true, MaximumSize = new(920, 0), Text = "Combinação: abra Runeshape Combinations no jogo para ver a sugestão." };
    Poe2Runeforge? runeforge;
    readonly Label status = new() { AutoSize = true, MaximumSize = new(920, 0), Text = "Abra uma Expedition no mapa ou Grand Expedition e clique Conectar." };
    readonly Label result = new() { AutoSize = true, MaximumSize = new(920, 0), Text = "Aguardando dados." };
    readonly Button attach = new() { Text = "Conectar", AutoSize = true };
    readonly Button calculate = new() { Text = "Calcular / recalcular", AutoSize = true };
    readonly Button clear = new() { Text = "Limpar rota", AutoSize = true };
    readonly Button refreshPrices = new() { Text = "Atualizar preços", AutoSize = true };
    readonly Button editWeights = new() { Text = "Pesos dos alvos / remnants", AutoSize = true };
    readonly CheckBox showMapPrices = new() { Text = "Preços no mapa", Checked = true, AutoSize = true };
    ExpeditionWeightProfile lootWeights = WeightStorage.Load();
    OverlayPriceMarker[] priceMarkers = [];
    readonly CheckBox usePrices = new() { Text = "Considerar preços", Checked = true, AutoSize = true };
    readonly TextBox leagueOverride = new() { Width = 120, PlaceholderText = "Liga automática" };
    readonly NumericUpDown priceWeight = new() { Minimum = 1, Maximum = 2000, Value = 250, Width = 75 };
    readonly NumericUpDown corruptionMinimum = new() { Minimum = 0, Maximum = 2000, Value = 30, Width = 65 };
    readonly Label marketStatus = new() { AutoSize = true, MaximumSize = new(920, 0), Text = "Mercado: aguardando liga." };
    readonly PriceBook market = new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ExpeditionPather", "price_cache.json"));
    string marketLeague = "";
    double marketRate = 0;
    bool marketReady;
    bool marketEnabled => usePrices.Checked;
    readonly CheckBox auto = new() { Text = "Calcular automaticamente", Checked = true, AutoSize = true };
    readonly NumericUpDown seconds = new() { Minimum = 1, Maximum = 20, Value = 5, Width = 60 };
    readonly NumericUpDown bombBudget = new() { Minimum = 0, Maximum = 99, Value = 0, Width = 55 };
    bool syncingRuneWeights;
    readonly NumericUpDown offsetX = new() { Minimum = -1000, Maximum = 1000, Width = 70 };
    readonly NumericUpDown offsetY = new() { Minimum = -1000, Maximum = 1000, Width = 70 };
    readonly NumericUpDown scale = new() { Minimum = 50, Maximum = 150, Value = 100, Width = 65 };
    readonly CheckedListBox dangers = new() { Width = 210, Height = 145, CheckOnClick = true };
    readonly Dictionary<string, NumericUpDown> weightControls = new(StringComparer.OrdinalIgnoreCase);
    readonly DataGridView monoliths = new() {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect
    };
    readonly TextBox details = new() { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    readonly Dictionary<uint, int> verifiedSlots = new();
    readonly Dictionary<uint, (Poe2Expedition.Target Target, Poe2Live.MonolithState State)> cachedMonoliths = new();
    ProcessHandle? process;
    MemoryReader? reader;
    Poe2Live? live;
    Poe2Expedition? expedition;
    ExpeditionClientRange? clientRange;
    bool rangeFromClient;
    float? lastClientRange;
    CancellationTokenSource? solving;
    Poe2Expedition.Snapshot snapshot = Poe2Expedition.Snapshot.None;
    Poe2Live.TerrainData? terrain;
    RouteDisplayState routeDisplay = new();
    readonly ExpeditionEncounters encounters = new();
    uint activeEncounter;
    sealed record EncounterView(Poe2Expedition Reader, RouteDisplayState Display, Poe2Expedition.Snapshot Snapshot,
        bool ManualPause, bool Reposition, float ObservedRange, float? ClientRange, string Details, string Result);
    readonly Dictionary<uint,EncounterView> encounterViews = new();
    ExpeditionPlanner.PlanResult? route => routeDisplay.Plan;
    nint area;
    uint hash;
    int stableTicks;
    string signature = "";
    string plannedSignature = "";
    string rowSignature = "";
    bool manualPause, updatingRows, closing;
    bool routeNeedsReposition;
    float observedPlacementRange;
    string rangeStoreKey = "";
    readonly Dictionary<uint, (bool Corrupt, string Text)> corruptionAdvice = new();
    DateTime nextTerrainTry;

    public PlannerWindow()
    {
        Text = $"Expedition Pather v{GitHubUpdates.VersionLabel} — Expeditions";
        ClientSize = new(1080, 760);
        MinimumSize = new(800, 540);
        Font = new Font("Segoe UI", 10);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        Controls.Add(layout);
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        actions.Controls.AddRange([attach, calculate, clear, auto, editWeights, detailedOverlay, advancedSettings, showRouteDetails]);
        var advancedActions = new FlowLayoutPanel {AutoSize=true,WrapContents=true};
        advancedActions.Controls.AddRange([Caption("Busca (s)"),seconds,showWorldRoute,Caption("Bombas (0 = auto)"),bombBudget]);
        bombBudget.ValueChanged += (_,_) => InvalidatePlan();
        advancedActions.Controls.Add(worldStatus);
        actions.Controls.Add(updateButton);
        advancedActions.Controls.Add(updateStatus);
        updateButton.Click += async (_, _) => { if (stagedUpdate is not null) Close(); else await CheckUpdatesAsync(); };
        updateTimer.Tick += async (_, _) => await CheckUpdatesAsync();
        Shown += async (_, _) => { updateTimer.Start(); await CheckUpdatesAsync(); };
        layout.Controls.Add(actions, 0, 0);
        layout.Controls.Add(status, 0, 1);
        var marketRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Visible=false };
        marketRow.Controls.AddRange([usePrices, Caption("Score/div"), priceWeight, leagueOverride, refreshPrices, showMapPrices, marketStatus]);
        marketRow.Controls.Add(combinationStatus);
        marketRow.Controls.Add(Caption("Corrupção: limite extra (0 desativa)"));
        marketRow.Controls.Add(corruptionMinimum);
        layout.Controls.Add(marketRow, 0, 2);
        var settings = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Visible=false };
        settings.Controls.Add(advancedActions);
        var weights = new FlowLayoutPanel { Width = 670, Height = 175, WrapContents = true };
        foreach (var (name, weight) in ExpeditionRunePriority.DefaultWeights())
        {
            var saved = lootWeights.RuneWeights.GetValueOrDefault(name,weight);
            var input = new NumericUpDown { Minimum = -5000, Maximum = 5000, Value = (decimal)Math.Clamp(saved,-5000,5000), Width = 60 };
            weightControls[name] = input;
            weights.Controls.Add(Caption(name)); weights.Controls.Add(input);
            input.ValueChanged += (_, _) =>
            {
                if (syncingRuneWeights) return;
                lootWeights.RuneWeights[name]=(double)input.Value;
                try { WeightStorage.Save(lootWeights); } catch (Exception ex) { AppDiagnostics.Write("weights",ex.Message); }
                InvalidatePlan();
            };
        }
        weights.Controls.Add(Caption("Mapa X")); weights.Controls.Add(offsetX);
        weights.Controls.Add(Caption("Y")); weights.Controls.Add(offsetY);
        weights.Controls.Add(Caption("Escala %")); weights.Controls.Add(scale);
        weights.Controls.Add(Caption("Coroas lidas automaticamente; ? indica propagação não confirmada."));
        foreach (var d in ExpeditionPlanner.DangerCatalog)
            dangers.Items.Add(d.Label, d.DefaultWarn);
        dangers.ItemCheck += (_, _) => BeginInvoke(new Action(InvalidatePlan));
        settings.Controls.Add(dangers); settings.Controls.Add(weights);
        layout.Controls.Add(settings, 0, 3);
        AddColumn("id", "ID", true, 45);
        AddColumn("holes", "Slots", true, 45);
        AddColumn("gold", "Propagação", false, 90);
        AddColumn("rune", "Runas / garantia", true, 110);
        AddColumn("weight", "Peso", true, 45);
        AddColumn("recipe", "Recompensa possível", true, 210);
        AddColumn("price", "Valor estimado", true, 80);
        AddColumn("capture", "Na rota", true, 75);
        AddColumn("action", "Avaliação", true, 140);
        corruptionMinimum.ValueChanged += (_, _) => { UpdateCorruptionAdvice(); UpdateOverlayPrices(); rowSignature = ""; UpdateRows(); };
        monoliths.CellEndEdit += (_, e) =>
        {
            if (updatingRows || e.RowIndex < 0 || e.ColumnIndex != 2) return;
            var row = monoliths.Rows[e.RowIndex];
            if (row.Tag is not uint id) return;
            int.TryParse(Convert.ToString(row.Cells[2].Value), out var slot);
            verifiedSlots[id] = Math.Clamp(slot, 0, cachedMonoliths[id].State.HoleCount);
            InvalidatePlan();
        };
        layout.Controls.Add(monoliths, 0, 4);
        layout.Controls.Add(result, 0, 5);
        layout.Controls.Add(details, 0, 6);
        details.Visible=false;
        advancedSettings.CheckedChanged += (_,_) => { marketRow.Visible=advancedSettings.Checked; settings.Visible=advancedSettings.Checked; };
        showRouteDetails.CheckedChanged += (_,_) =>
        {
            details.Visible=showRouteDetails.Checked;
            layout.RowStyles[4].Height=showRouteDetails.Checked?65:100;
            layout.RowStyles[6].SizeType=showRouteDetails.Checked?SizeType.Percent:SizeType.Absolute;
            layout.RowStyles[6].Height=showRouteDetails.Checked?35:0;
        };
        attach.Click += (_, _) => Connect();
        calculate.Click += (_, _) => { manualPause = false; Scan(); StartSearch(force: true); };
        clear.Click += (_, _) => { manualPause = true; CancelSearch(); routeDisplay.Clear(); UpdateOverlayPrices(); HideRouteOverlays(); result.Text = "Rota limpa. Clique Calcular para reativar."; };
        priceWeight.ValueChanged += (_, _) => InvalidatePlan();
        editWeights.Click += (_, _) =>
        {
            using var dialog = new WeightsDialog(lootWeights);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            lootWeights = dialog.Profile;
            syncingRuneWeights=true;
            foreach (var (name,input) in weightControls)
                input.Value=(decimal)Math.Clamp(lootWeights.RuneWeights.GetValueOrDefault(name,1),-5000,5000);
            syncingRuneWeights=false;
            try { WeightStorage.Save(lootWeights); }
            catch (Exception ex) { MessageBox.Show(this, "Pesos aplicados, mas não foi possível salvar: " + ex.Message); }
            InvalidatePlan();
            Scan();
        };
        usePrices.CheckedChanged += (_, _) => { InvalidatePlan(); Scan(); };
        leagueOverride.Leave += (_, _) => { market.SetLeagueOverride(leagueOverride.Text); InvalidatePlan(); Scan(); };
        refreshPrices.Click += (_, _) => { market.SetLeagueOverride(leagueOverride.Text); Scan(); if (marketEnabled && marketLeague.Length > 0) market.ForceRefresh(); };
        auto.CheckedChanged += (_, _) => { if (auto.Checked) { manualPause = false; InvalidatePlan(); } };
        scanTimer.Tick += (_, _) => Scan();
        drawTimer.Tick += (_, _) => Draw();
        scanTimer.Start();
        drawTimer.Start();
        DarkTheme.Apply(this);
    }

    static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(5, 7, 2, 3) };

    void AddColumn(string name, string header, bool readOnly, float weight)
    {
        monoliths.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, ReadOnly = readOnly, FillWeight = weight });
    }

    void InvalidatePlan() => InvalidatePlan(preservePreview: true);

    void InvalidatePlan(bool preservePreview)
    {
        CancelSearch();
        plannedSignature = "";
        stableTicks = 0;
        if (preservePreview) routeDisplay.Invalidate();
        else routeDisplay.Clear();
        UpdateOverlayPrices();
        if (!preservePreview) HideRouteOverlays();
        if (routeDisplay.NeedsRecalculation)
            result.Text = "ROTA ANTERIOR EM PRÉVIA: aguarde o recálculo antes de posicionar bombas. Se o cálculo automático estiver desativado, clique Calcular.";
    }

    void Connect()
    {
        Disconnect();
        try
        {
            process = ProcessHandle.AttachToPoE();
            if (process is null) { status.Text = "PoE 2 não encontrado."; return; }
            reader = new MemoryReader(process);
            runeforge = new Poe2Runeforge(reader);
            foreach (var slot in AobScanner.FindGameStateSlots(process, reader))
            {
                var candidate = new Poe2Live(reader, slot);
                if (!candidate.TryResolve(out _, out _, out _)) continue;
                live = candidate;
                break;
            }
            if (live is null) { Disconnect(); status.Text = "Não foi possível resolver o cliente. Entre em uma área e tente novamente."; return; }
            clientRange = ExpeditionClientRange.Resolve(process, reader);
            AppDiagnostics.Write("client-range-resolver", clientRange?.Configuration.ToString() ?? "Client signature not recognized; estimated fallback only.");
            expedition = new Poe2Expedition(reader);
            status.Text = "Conectado. Aguardando Expedition no mapa ou Grand Expedition.";
            Scan();
        }
        catch (Exception ex) { Disconnect(); status.Text = "Conexão recusada ou indisponível: " + ex.Message; }
    }

    void Disconnect()
    {
        ResetArea();
        process?.Dispose();
        process = null; reader = null; live = null; expedition = null; runeforge = null; clientRange = null;
    }

    void ResetArea()
    {
        CancelSearch();
        area = 0; hash = 0; terrain = null; routeDisplay.Clear(); stableTicks = 0; nextTerrainTry = DateTime.MinValue;
        signature = ""; plannedSignature = ""; rowSignature = ""; snapshot = Poe2Expedition.Snapshot.None; manualPause = false;
        cachedMonoliths.Clear(); verifiedSlots.Clear(); priceMarkers = []; expedition?.Reset();
        encounters.Clear(); encounterViews.Clear(); activeEncounter=0; routeDisplay=new();
        routeNeedsReposition = false;
        observedPlacementRange = 0;
        rangeFromClient = false;
        lastClientRange = null;
        mapVisibility.Reset();
        nextCombinationRead = 0;
        routeFrame.Reset(); nextOverlayRaise = 0;
        corruptionAdvice.Clear();
        monoliths.Rows.Clear(); overlay.Hide(); details.Clear();
        combinationOverlay.Hide();
        worldOverlay.Hide();
    }

    void ActivateEncounter(uint id,string code)
    {
        if(activeEncounter!=0 && expedition is not null)
            encounterViews[activeEncounter]=new(expedition,routeDisplay,snapshot,manualPause,routeNeedsReposition,
                observedPlacementRange,lastClientRange,details.Text,result.Text);
        CancelSearch();
        activeEncounter=id;
        var saved=encounterViews.GetValueOrDefault(id);
        expedition=saved?.Reader ?? new Poe2Expedition(reader!);
        routeDisplay=saved?.Display ?? new RouteDisplayState();
        snapshot=saved?.Snapshot ?? Poe2Expedition.Snapshot.None;
        manualPause=saved?.ManualPause ?? false; routeNeedsReposition=saved?.Reposition ?? false;
        rangeStoreKey=$"{process!.ProcessId}:{hash}:{code}:encounter-{id}:complete-charges-v2";
        observedPlacementRange=saved?.ObservedRange ?? ObservedRangeStore.Load(rangeStoreKey);
        lastClientRange=saved?.ClientRange; rangeFromClient=false;
        stableTicks=0; signature=""; plannedSignature=""; rowSignature="";
        cachedMonoliths.Clear(); verifiedSlots.Clear(); corruptionAdvice.Clear(); priceMarkers=[];
        monoliths.Rows.Clear(); details.Text=saved?.Details ?? ""; result.Text=saved?.Result ?? "Aguardando dados desta Expedition.";
        mapVisibility.Reset(); routeFrame.Reset(); nextCombinationRead=0;
        HideRouteOverlays(); combinationOverlay.Hide();
        AppDiagnostics.Write("encounter-change",$"detonator={id}; restored={saved is not null}");
    }

    void Scan()
    {
        if (live is null || expedition is null || closing) return;
        try
        {
            if (!live.TryResolve(out var ingame, out var currentArea, out var player))
            {
                // Preserve the plan until a different, successfully read area is confirmed.
                status.Text = "Leitura temporariamente indisponível; aguardando a área sem apagar a rota."; return;
            }
            var code = live.AreaCode(currentArea);
            var currentHash = live.AreaHash(currentArea);
            if (string.IsNullOrWhiteSpace(code) || currentHash == 0)
            {
                status.Text = "Identidade da área temporariamente indisponível; mantendo a rota.";
                return;
            }
            if (currentArea != area || currentHash != hash)
            {
                AppDiagnostics.Write("area-change", $"{area:X}/{hash} -> {currentArea:X}/{currentHash}; {code}");
                ResetArea(); area = currentArea; hash = currentHash;
                rangeStoreKey = $"{process!.ProcessId}:{hash}:{code}:complete-charges-v2";
                observedPlacementRange = ObservedRangeStore.Load(rangeStoreKey);
            }
            UpdateMarket(currentArea);
            var allEntities = live.Entities(currentArea, player, expeditionOnly: true);
            if(snapshot.Detonated)encounters.Complete(activeEncounter);
            bool repartitioned=encounters.Update(allEntities);
            if(repartitioned)
            {
                CancelSearch(); routeDisplay.Clear();
                foreach(var view in encounterViews.Values)view.Display.Clear();
                plannedSignature="";
            }
            if(live.PlayerWorld(player) is not { } playerWorld)return;
            var playerGrid=new Vec(playerWorld.X/Poe2.WorldToGridRatio,playerWorld.Y/Poe2.WorldToGridRatio);
            uint selected=encounters.Select(playerGrid,activeEncounter,snapshot.KnownPlacedCount>0);
            if(selected==0) { status.Text="Conectado — procurando detonador de Expedition."; return; }
            if(selected!=activeEncounter)ActivateEncounter(selected,code);
            if(encounters.IsCompleted(selected))
            {
                if(!snapshot.Detonated) { snapshot=snapshot with {Detonated=true}; InvalidatePlan(preservePreview:false); }
                status.Text=$"Expedition #{selected} detonada — aproxime-se de outro detonador.";
                return;
            }
            var entities=encounters.Filter(allEntities,selected);
            var s = expedition!.Read(live, ingame, currentArea, code, entities);
            s=s with {Targets=s.Targets.Where(t=>encounters.Owns(selected,t.Id)).ToArray(),
                Remnants=s.Remnants.Where(r=>encounters.Owns(selected,r.Id)).ToArray()};
            float previousObservedRange = observedPlacementRange;
            observedPlacementRange = ExpeditionGeometry.ObserveCompleteRange(s.PlacedExplosives, s.PlacedExplosiveIds,
                s.TotalExplosives, s.RemainingExplosives, s.CounterVerified, observedPlacementRange);
            if (observedPlacementRange > previousObservedRange) ObservedRangeStore.Save(rangeStoreKey, observedPlacementRange);
            AppDiagnostics.Write("range", $"base={s.AutoRangeGrid:0.##}; observed={observedPlacementRange:0.##}");
            rangeFromClient = false;
            if (clientRange is not null && clientRange.TryRead(currentArea, out var effectiveRange))
            {
                rangeFromClient = true;
                lastClientRange = effectiveRange.Maximum;
                s = s with { AutoRangeGrid = effectiveRange.Maximum };
                AppDiagnostics.Write("client-range", $"maximum={effectiveRange.Maximum}; modifier={effectiveRange.ModifierPercent}; grand={effectiveRange.GrandExpedition}");
            }
            else if (lastClientRange is { } knownRange)
            {
                rangeFromClient = true;
                s = s with { AutoRangeGrid = knownRange };
            }
            else s = s with { AutoRangeGrid = Math.Max(s.AutoRangeGrid, observedPlacementRange) };
            bool geometryChanged = snapshot.HasEncounter &&
                (snapshot.AutoRangeGrid != s.AutoRangeGrid || snapshot.AutoRadiusGrid != s.AutoRadiusGrid || snapshot.TotalExplosives != s.TotalExplosives);
            string geometryChange = $"bombas {snapshot.TotalExplosives}->{s.TotalExplosives}; alcance {snapshot.AutoRangeGrid:0.##}->{s.AutoRangeGrid:0.##}; raio {snapshot.AutoRadiusGrid:0.##}->{s.AutoRadiusGrid:0.##}; contador={s.CounterVerified}";
            snapshot = s;
            if (s.CounterVerified && s.KnownPlacedCount == 0) routeNeedsReposition = false;
            if (!s.HasEncounter || s.Detonated)
            {
                if (route is not null || solving is not null) InvalidatePlan(preservePreview: false);
                status.Text = s.Detonated ? "Expedição detonada." : "Aguardando detonador.";
                return;
            }
            if (!s.CounterVerified)
            {
                status.Text = "Contador temporariamente indisponível; mantendo a última rota válida.";
                return;
            }
            if (!routeDisplay.AllowsAutomaticRefresh(s.KnownPlacedCount)) CancelSearch();
            AppDiagnostics.Write("charges", $"total={s.TotalExplosives}; restantes={s.RemainingExplosives}; colocadas={s.KnownPlacedCount}; visíveis={s.PlacedExplosives.Count}");
            if (terrain is null && DateTime.UtcNow >= nextTerrainTry)
            {
                nextTerrainTry = DateTime.UtcNow.AddSeconds(3);
                terrain = live.Terrain(currentArea);
            }

            bool preparing = Poe2Expedition.IsPreparingExpedition(s.HasEncounter, s.Detonated,
                s.TotalExplosives, s.RemainingExplosives, s.KnownPlacedCount);
            if (preparing)
            {
                int areaLevel = live.AreaLevel(currentArea);
                var weights = CurrentRuneWeights();
                var updated = new Dictionary<uint, (Poe2Expedition.Target Target, Poe2Live.MonolithState State)>();
                bool monolithChanged = false;
                foreach (var e in entities)
                {
                    if (!e.Metadata.Contains("Expedition2Encounter", StringComparison.OrdinalIgnoreCase)) continue;
                    var m = live.ReadMonolith(e.Address);
                    if (!m.Resolved) continue;
                    if(m.GuaranteedMask==0 && cachedMonoliths.TryGetValue(e.Id,out var knownGold) &&
                        m.HoleCount==knownGold.State.HoleCount && m.AnchorIdx==knownGold.State.AnchorIdx && m.AnchorPos==knownGold.State.AnchorPos &&
                        m.IsCorrupted==knownGold.State.IsCorrupted && m.FixedRecipeId==knownGold.State.FixedRecipeId)
                        m=m with {GuaranteedMask=knownGold.State.GuaranteedMask};
                    if (cachedMonoliths.TryGetValue(e.Id, out var previous) && MonolithChanged(previous.State, m))
                    {
                        verifiedSlots.Remove(e.Id);
                        monolithChanged = true;
                    }
                    var offers = RuneMonolithCatalog.Instance.Offers(m, areaLevel);
                    var target = ValueTarget(e.Id, e.Grid, e.World, e.Metadata, m, offers, weights);
                    updated[e.Id] = (target, m);
                }
                // Preserve already discovered targets in this area and apply the current weights to them.
                foreach (var (id, entry) in cachedMonoliths)
                {
                    if (updated.ContainsKey(id)) continue;
                    var m = entry.State;
                    var offers = RuneMonolithCatalog.Instance.Offers(m, areaLevel);
                    var old = entry.Target;
                    updated[id] = (ValueTarget(id, old.Grid, old.World, old.SubMeta, m, offers, weights), m);
                }
                foreach (var (id, entry) in updated) cachedMonoliths[id] = entry;
                s = s with { Targets = s.Targets.Concat(cachedMonoliths.Values.Select(x => x.Target)).ToArray() };
                snapshot = s;
                var nextSig = $"{s.TotalExplosives}/{s.AutoRadiusGrid}/{s.AutoRangeGrid}/{terrain is not null}/{marketEnabled}/{marketReady}/{marketRate:F3}/{priceWeight.Value}:" +
                    string.Join(";", s.Targets.Where(RelevantForPlan).OrderBy(t => t.Id).Select(t => $"{t.Id},{t.Kind},{t.Grid.X:F1},{t.Grid.Y:F1},{t.RuneWeight},{t.ValueEx:F3},{t.RuneName},{t.Label},{t.PriorityBonus},{t.RunePenalty},{t.Avoid},{t.ChestTier}")) + "|" +
                    string.Join(";", s.Remnants.OrderBy(r => r.Id).Select(r => r.Id + ":" + string.Join(",", r.Mods))) + "|" +
                    string.Join(";", cachedMonoliths.OrderBy(p => p.Key).Select(p =>
                        $"{p.Key}:{p.Value.State.HoleCount}:{p.Value.State.AnchorIdx}:{p.Value.State.AnchorPos}:{p.Value.State.IsUnique}:{p.Value.State.GuaranteedMask}:{p.Value.State.IsCorrupted}:{p.Value.State.FixedRecipeId}:{p.Value.State.FixedRecipeRunes}"));
                if (nextSig != signature)
                {
                    signature = nextSig; stableTicks = 0;
                    if (monolithChanged || geometryChanged)
                    {
                        AppDiagnostics.Write("route-invalidation", $"monolithChanged={monolithChanged}; geometryChanged={geometryChanged}; {geometryChange}");
                        CancelSearch(); routeDisplay.Invalidate();
                        result.Text = "ROTA EM RECÁLCULO: prévia da rota anterior; aguarde antes de posicionar bombas.";
                        plannedSignature = "";
                    }
                }
                else stableTicks++;
                AppDiagnostics.Write("scan", $"stable={Math.Min(stableTicks, 3)}; targets={s.Targets.Count}; monoliths={cachedMonoliths.Count}; verified={s.CounterVerified}");
                UpdateCorruptionAdvice();
                UpdateOverlayPrices();
                if (!monoliths.IsCurrentCellInEditMode) UpdateRows();
                if (auto.Checked && !manualPause && routeDisplay.AllowsAutomaticRefresh(s.KnownPlacedCount) &&
                    (stableTicks >= 2 || routeDisplay.NeedsRecalculation || monolithChanged || geometryChanged) && signature != plannedSignature && solving is null &&
                    (!marketEnabled || marketReady || cachedMonoliths.Count == 0 || cachedMonoliths.Values.Any(e => e.Target.PriorityBonus > 0)))
                    StartSearch();
            }
            status.Text = $"{(s.IsLogbook?"Grand Expedition":"Expedition no mapa")} #{activeEncounter} ({encounters.Count} detectadas) • Explosivos {s.RemainingExplosives}/{s.TotalExplosives}   •   Remnants: {s.Remnants.Count}   •   Monólitos: {cachedMonoliths.Count}   •   Alvos: {s.Targets.Count}   •   Terreno: {(terrain is null ? "aguardando" : "OK")} • Alcance: {s.AutoRangeGrid:0.##}{(rangeFromClient ? " (cliente)" : observedPlacementRange >= s.AutoRangeGrid ? " (observado)" : " (estimativa)")} • Raio: {s.AutoRadiusGrid:0.#}";
        }
        catch (Exception ex)
        {
            status.Text = "Leitura interrompida: " + ex.Message;
            AppDiagnostics.Write("scan-error", ex.ToString());
        }
    }

    void UpdateMarket(nint currentArea)
    {
        if (live is null) return;
        if (!marketEnabled)
        {
            marketReady = false; marketRate = 0;
            marketStatus.Text = "Mercado desativado — apenas runas.";
            return;
        }
        var detected = live.LeagueName(currentArea);
        var manual = leagueOverride.Text.Trim();
        marketLeague = manual.Length > 0 ? manual : detected;
        if (string.IsNullOrWhiteSpace(marketLeague))
        {
            marketReady = false; marketRate = 0;
            marketStatus.Text = "Não foi possível detectar a liga; informe-a manualmente.";
            return;
        }
        market.SetDetectedLeague(detected);
        market.SetLeagueOverride(manual);
        market.RefreshIfDue();
        marketReady = market.ReadyForLeague(marketLeague) && market.HasDivineRate;
        marketRate = marketReady ? market.ExPerDivine : 0;
        marketStatus.Text = marketReady
            ? $"Mercado: {market.League} | 1 div = {marketRate:F1} ex | {market.LastFetchUtc.ToLocalTime():HH:mm}"
            : $"Mercado: aguardando preços de {marketLeague} ({market.Status}).";
    }

    static bool MonolithChanged(Poe2Live.MonolithState before, Poe2Live.MonolithState after) =>
        before.HoleCount != after.HoleCount || before.AnchorIdx != after.AnchorIdx ||
        before.AnchorPos != after.AnchorPos || before.IsUnique != after.IsUnique || before.GuaranteedMask!=after.GuaranteedMask || before.IsCorrupted!=after.IsCorrupted || before.FixedRecipeRunes!=after.FixedRecipeRunes || before.FixedRecipeId!=after.FixedRecipeId;

    ExpeditionPlanner.MonolithDecision? PlannedDecision(uint id) => route?.Steps.SelectMany(step=>step.Monoliths ?? Array.Empty<ExpeditionPlanner.MonolithDecision>()).FirstOrDefault(decision=>decision.Id==id);

    ushort GoldMask(uint id,Poe2Live.MonolithState state) => verifiedSlots.GetValueOrDefault(id) is >0 and var slot
        ? ExpeditionGoldSlots.Decode(new[]{slot-1},state.HoleCount):state.GuaranteedMask;

    Dictionary<string,double> CurrentRuneWeights() => new(lootWeights.RuneWeights,StringComparer.OrdinalIgnoreCase);

    bool RelevantForPlan(Poe2Expedition.Target t) => t.Kind switch
    {
        Poe2Expedition.TargetKind.NormalMonster => lootWeights.NormalMonster > 0,
        Poe2Expedition.TargetKind.ChestOther or Poe2Expedition.TargetKind.ChestJewellery or
            Poe2Expedition.TargetKind.ChestEssence or Poe2Expedition.TargetKind.ChestFragments or
            Poe2Expedition.TargetKind.ChestArmour or Poe2Expedition.TargetKind.ChestWeapon => lootWeights.OtherChest > 0,
        Poe2Expedition.TargetKind.Cave => lootWeights.CaveRunic > 0 || lootWeights.CaveArtifact > 0,
        Poe2Expedition.TargetKind.Boss => lootWeights.BossRunic > 0,
        _ => true
    };

    void UpdateCorruptionAdvice()
    {
        corruptionAdvice.Clear();
        if (live is null || area == 0) return;
        int level = live.AreaLevel(area);
        var weights = CurrentRuneWeights();
        bool priced = marketEnabled && marketReady;
        foreach (var (id, entry) in cachedMonoliths)
        {
            var m = entry.State;
            var offers = RuneMonolithCatalog.Instance.Offers(m, level);
            var rows = offers.GroupBy(o => (o.DisplayName, o.Count)).Select(g =>
                new Poe2Runeforge.RuneReward(g.Key.Count, g.Key.DisplayName, 0, 0, 0, 0,GoldMask(id,m))).ToArray();
            var choice = RuneshapeRecommendation.Choose(rows, priced ? market.UnitEx : null, weights,
                row => offers.Where(o => o.DisplayName == row.Name && o.Count == row.Count).ToArray(),
                priced && marketRate > 0 ? (double)priceWeight.Value / marketRate : 0, lootWeights.BlockedRunes,PlannedDecision(id)?.PreviousRuneChances);
            var advice=ExpeditionCorruption.Assess(choice,m.HoleCount,(double)corruptionMinimum.Value,marketEnabled,marketRate,offers.Count>0,entry.Target.Avoid,m.IsCorrupted);
            bool corrupt=advice.Suggest;
            string text=(corrupt?"CORROMPER: ":"")+advice.Reason;
            corruptionAdvice[id] = (corrupt, text);
        }
    }

    Poe2Expedition.Target ValueTarget(uint id, Vec grid, POE2Radar.Core.Game.Vector3 world, string metadata,
        Poe2Live.MonolithState state, IReadOnlyList<RuneMonolithCatalog.Offer> offers, IReadOnlyDictionary<string, double> weights)
    {
        Func<string, double?>? prices = marketEnabled && marketReady ? market.UnitEx : null;
        double priceScore = marketEnabled && marketReady && marketRate > 0 ? (double)priceWeight.Value / marketRate : 0;
        var choice = ExpeditionRewardValue.Choose(offers, weights, state.HoleCount, verifiedSlots.GetValueOrDefault(id), prices, priceScore, lootWeights.BlockedRunes,GoldMask(id,state));
        var recipeChoices=offers.Select(offer=>ExpeditionRewardValue.Choose(new[]{offer},weights,state.HoleCount,
            verifiedSlots.GetValueOrDefault(id),prices,priceScore,lootWeights.BlockedRunes,GoldMask(id,state))).ToArray();
        var rune = choice.Rune;
        bool unavailable=state.IsCorrupted && offers.Count==0;
        string label = $"{state.HoleCount} slots • {(rune.Rune.Length > 0 ? rune.Rune : "runa desconhecida")}";
        if (choice.Reward.Length > 0) label += $" • {choice.Count}x {choice.Reward}";
        if(rune.VerifiedSlot) label="GARANTIDA • "+label;
        if(state.IsCorrupted) label="CORROMPIDO • receita fixa • "+label;
        if(unavailable) label="CORROMPIDO • aguardando receita fixa";
        if (choice.PriorityBonus > 0) label = "PRIORIDADE ALTA • " + label;
        if (choice.RunePenalty > 0) label += $" • penalidade {choice.AvoidedRunes}: −{choice.RunePenalty:0.#}";
        if (choice.Blocked) label = "BLOQUEADO • " + label;
        return new(id, grid, world, Poe2Expedition.TargetKind.Monolith, metadata, choice.Exalted, label,
            rune.Rune, rune.Weight, state.HoleCount, choice.PriorityBonus,choice.RunePenalty,choice.Blocked||unavailable,unavailable?"Receita fixa não identificada":choice.AvoidedRunes,rune.PropagationRunes,recipeChoices,choice.SecondaryScore);
    }

    string FormatPrice(double ex) => marketRate > 0 && ex >= marketRate ? $"{ex / marketRate:0.##} div" : $"{ex:0.##} ex";

    bool Covered(Poe2Expedition.Target target, ExpeditionPlanner.PlanResult? plan, float radius) =>
        plan is not null && plan.Steps.Any(step => Vec.DistanceSquared(step.Grid, target.Grid) <= radius * radius);

    void UpdateOverlayPrices()
    {
        // Reuse the already-read entity positions and already-fetched market values.
        // No additional game-memory reads or separate pricing requests for the overlay.
        priceMarkers = cachedMonoliths.Values.Select(entry =>
        {
            var t = entry.Target;
            bool corrupt = corruptionAdvice.TryGetValue(t.Id, out var advice) && advice.Corrupt;
            double value = PlannedDecision(t.Id)?.ValueEx ?? t.ValueEx;
            string price = value > 0 ? FormatPrice(value) : "sem preço";
            string note = entry.State.IsCorrupted ? " • Corrompido" : corrupt ? " • Corromper" : t.Avoid ? " • Bloqueado" : "";
            return new OverlayPriceMarker(t.Grid, price + note,
                value > 0, marketRate > 0 && value >= marketRate,
                route is not null, Covered(t, route, snapshot.AutoRadiusGrid), corrupt, t.PriorityBonus > 0 && !t.Avoid,t.Avoid);
        }).ToArray();
    }

    void UpdateRows()
    {
        var nextRows = $"{marketRate:F3}/{marketEnabled}/{marketReady}/{corruptionMinimum.Value}:" + string.Join("|", cachedMonoliths.OrderBy(p => p.Key).Select(p =>
            $"{p.Key}:{p.Value.Target.Label}:{p.Value.Target.RuneWeight}:{p.Value.Target.ValueEx:F3}:{GoldMask(p.Key,p.Value.State)}:{route is not null}:{Covered(p.Value.Target, route, snapshot.AutoRadiusGrid)}:{corruptionAdvice.GetValueOrDefault(p.Key).Text}"));
        if (rowSignature == nextRows) return;
        rowSignature = nextRows;
        updatingRows = true;
        try
        {
            monoliths.Rows.Clear();
            foreach (var (id, entry) in cachedMonoliths.OrderByDescending(p=>p.Value.Target.PriorityBonus).ThenByDescending(p => PlannedDecision(p.Key)?.RuneScore??p.Value.Target.RuneWeight).ThenByDescending(p => p.Value.Target.ValueEx))
            {
                var t = entry.Target;
                bool hit = Covered(t, route, snapshot.AutoRadiusGrid);
                var decision=PlannedDecision(id);
                ushort mask=GoldMask(id,entry.State);
                string propagation=mask==0?"?":string.Join(" + ",Enumerable.Range(0,entry.State.HoleCount).Where(slot=>(mask&(1<<slot))!=0).Select(slot=>slot+1));
                int i = monoliths.Rows.Add(id, t.RuneSlots, propagation,
                    decision?.Rune ?? (t.RuneName.Length == 0 ? "?" : t.RuneName), (decision?.RuneScore??t.RuneWeight).ToString("0.#"),
                    decision is null?t.Label:(entry.State.IsCorrupted?"CORROMPIDO • ":"")+decision.Label,
                    (decision?.ValueEx??t.ValueEx) > 0 ? FormatPrice(decision?.ValueEx??t.ValueEx) : "sem preço", route is null ? "—" : hit ? "Incluído" : "Fora",
                    corruptionAdvice.GetValueOrDefault(id).Text ?? "Aguardando avaliação");
                monoliths.Rows[i].Tag = id;
                monoliths.Rows[i].Cells[2].ReadOnly=entry.State.GuaranteedMask!=0;
                if (route is not null && !hit && marketRate > 0 && t.ValueEx >= marketRate)
                    monoliths.Rows[i].DefaultCellStyle.BackColor = Color.FromArgb(65,35,42);
                if (corruptionAdvice.GetValueOrDefault(id).Corrupt)
                    monoliths.Rows[i].Cells[8].Style.BackColor = Color.FromArgb(91,47,34);
                if (t.PriorityBonus > 0 && !t.Avoid) monoliths.Rows[i].Cells[8].Style.BackColor = Color.FromArgb(80,67,27);
                if (t.Avoid) monoliths.Rows[i].Cells[8].Style.BackColor = Color.FromArgb(91,47,34);
            }
        }
        finally { updatingRows = false; }
    }

    ExpeditionPlanner.Config Config()
    {
        var warn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (int i in dangers.CheckedIndices) warn.Add(ExpeditionPlanner.DangerCatalog[i].Key);
        float scorePerEx = marketEnabled && marketReady && marketRate > 0
            ? (float)((double)priceWeight.Value / marketRate) : 0;
        return lootWeights.ToConfig(warn, (float)seconds.Value, scorePerEx);
    }

    async void StartSearch(bool force = false)
    {
        if (marketEnabled && !marketReady && cachedMonoliths.Count > 0 && !cachedMonoliths.Values.Any(e => e.Target.PriorityBonus > 0))
        {
            result.Text = "Aguardando preços do poe.ninja. Desmarque Considerar preços para calcular sem valores.";
            return;
        }
        if (closing || !snapshot.HasEncounter || snapshot.Detonated || !snapshot.CounterVerified ||
            snapshot.TotalExplosives <= 0 || terrain is null || snapshot.Targets.Count == 0)
        {
            if (force) result.Text = "Aguarde contador, terreno e alvos antes de calcular.";
            return;
        }
        CancelSearch();
        if (force) routeDisplay.Invalidate();
        var cts = new CancellationTokenSource();
        solving = cts;
        var s = snapshot; var t = terrain; var currentSig = signature;
        var config = Config();
        int budget = bombBudget.Value > 0 ? Math.Min(s.TotalExplosives,(int)bombBudget.Value) : s.TotalExplosives;
        result.Text = "Calculando rota (1 thread)…";
        try
        {
            var candidate = await Task.Run(() => ExpeditionPlanner.SolveAsync(s, t, config, explosivesOverride: budget, ct: cts.Token));
            if (closing || cts.IsCancellationRequested || !ReferenceEquals(solving, cts)) return;
            routeDisplay.Replace(candidate);
            rowSignature="";
            UpdateCorruptionAdvice();
            AppDiagnostics.Write("route", $"steps={candidate.Steps.Count}; score={candidate.TotalScore:0.##}; range={s.AutoRangeGrid:0.##}; caboTotal={candidate.Steps.Sum(step=>step.TravelDistance):0.##}");
            AppDiagnostics.Write("route-points", $"0:{s.DetonatorGrid.X:0.#},{s.DetonatorGrid.Y:0.#} -> " +
                string.Join(" -> ", candidate.Steps.Select(step=>$"{step.Index}:{step.Grid.X:0.#},{step.Grid.Y:0.#} cabo={step.TravelDistance:0.#}")));
            plannedSignature = currentSig;
            var allMonoliths = s.Targets.Where(p => p.Kind == Poe2Expedition.TargetKind.Monolith).ToArray();
            var missed = allMonoliths.Where(p => !Covered(p, candidate, s.AutoRadiusGrid)).OrderByDescending(p => p.ValueEx).ToArray();
            result.Text = $"Rota: {candidate.Steps.Count}/{budget} explosivos | score {candidate.TotalScore:F1} | valor possível: {FormatPrice(candidate.TotalMonolithEx)} | fora: {FormatPrice(missed.Sum(p => p.ValueEx))} | avisos: {candidate.TotalWarningsHit} | {candidate.ElapsedMs / 1000:F1}s";
            routeNeedsReposition = snapshot.KnownPlacedCount > 0;
            if (routeNeedsReposition)
                result.Text = "ROTA COMPLETA REVISADA: remova e reposicione TODOS os explosivos. " + result.Text;
            var lines = candidate.Steps.Select(p => $"#{p.Index:00}   {p.ScoreDiff:+0.0;-0.0;0.0}   Cabo {p.TravelDistance:0.#}/{s.AutoRangeGrid:0.#}   Remnants +{p.NewRemnants}   Alvos +{p.NewLoot}   {p.Note}").ToList();
            if (missed.Length > 0)
            {
                lines.Add(""); lines.Add("MONÓLITOS FORA DA ROTA (valor possível; não significa que sejam alcançáveis)");
                lines.AddRange(missed.Select(p => $"{(p.ValueEx > 0 ? FormatPrice(p.ValueEx) : "sem preço")} • {p.Label}"));
            }
            details.Lines = lines.ToArray();
            UpdateOverlayPrices();
            if (!monoliths.IsCurrentCellInEditMode) UpdateRows();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!closing) result.Text = "Erro no cálculo: " + ex.Message + (routeDisplay.NeedsRecalculation ? " — prévia da rota anterior; clique Calcular para tentar novamente." : ""); plannedSignature = currentSig; }
        finally { if (ReferenceEquals(solving, cts)) solving = null; cts.Dispose(); }
    }

    void CancelSearch()
    {
        var cts = solving;
        solving = null;
        cts?.Cancel();
    }

    void Draw()
    {
        bool drawRoute = route is not null && route.Steps.Count > 0;
        bool drawPrices = showMapPrices.Checked && priceMarkers.Length > 0;
        if (closing || process is null || live is null)
        { HideRouteOverlays(); combinationOverlay.Hide(); return; }
        try
        {
            if (!WindowNative.ForegroundClient(process.ProcessId, out var rect))
            { HideRouteOverlays("jogo sem foco"); combinationOverlay.Hide(); nextCombinationRead = 0; return; }
            long now = Environment.TickCount64;
            if (!live.TryResolve(out var ingame, out var currentArea, out var player))
            { RetainRouteFrame(now, "estado do jogo indisponível"); combinationOverlay.Hide(); return; }
            if (now >= nextOverlayRaise)
            {
                nextOverlayRaise = now + 1000;
                foreach (var window in new Form[] { overlay, worldOverlay, combinationOverlay })
                    WindowNative.EnsureTopmost(window);
            }
            if (now >= nextCombinationRead)
            {
                nextCombinationRead = now + 200;
                try { DrawCombination(ingame, currentArea, rect); }
                catch (Exception ex) { combinationOverlay.Hide(); combinationStatus.Text = "Combinações: " + ex.Message; }
            }
            if ((!drawRoute && !drawPrices) || !snapshot.HasEncounter || snapshot.Detonated || area != currentArea)
            { HideRouteOverlays("sem rota/alvos ativos, detonação ou troca de área"); return; }
            uint currentHash = live.AreaHash(currentArea);
            if (currentHash == 0) { RetainRouteFrame(now, "identidade da área indisponível"); return; }
            if (currentHash != hash) { HideRouteOverlays("outra instância da área"); return; }
            if (live.PlayerGrid(player) is not { } p || !float.IsFinite(p.X) || !float.IsFinite(p.Y))
            { RetainRouteFrame(now, "posição do jogador indisponível"); return; }
            var map = live.ReadMap(ingame, currentArea);
            if (!float.IsFinite(map.Zoom) || map.Zoom <= 0 || !float.IsFinite(map.ShiftX) || !float.IsFinite(map.ShiftY))
            { RetainRouteFrame(now, "leitura do mapa indisponível"); return; }
            bool mapOpen = mapVisibility.Update(map.IsVisible, now);
            map = map with { IsVisible = mapOpen };
            worldStatus.Text = "";
            if (showWorldRoute.Checked && drawRoute && !map.IsVisible && runeforge?.PanelOpen != true)
            {
                var camera = live.CameraMatrix(ingame);
                var worldPlayer = live.PlayerWorld(player);
                if (camera is not null && worldPlayer is { } wp &&
                    WorldProjection.TryProject(wp, camera, rect.Width, rect.Height, out var playerScreen) &&
                    playerScreen.X >= 0 && playerScreen.X <= rect.Width && playerScreen.Y >= 0 && playerScreen.Y <= rect.Height)
                {
                    AppDiagnostics.Write("overlay", "world");
                    routeFrame.Confirm(now);
                    if (worldOverlay.Bounds != rect) worldOverlay.Bounds = rect;
                    worldOverlay.SetRoute(route!, snapshot.DetonatorWorld, snapshot.AutoRadiusGrid, camera, routeNeedsReposition, routeDisplay.NeedsRecalculation,
                        routeNeedsReposition?1:snapshot.KnownPlacedCount+1,detailedOverlay.Checked);
                    if (!worldOverlay.Visible) { worldOverlay.Show(); WindowNative.EnsureTopmost(worldOverlay); worldOverlay.Update(); }
                }
                else RetainRouteFrame(now, "câmera indisponível");
            }
            else if (!map.IsVisible)
            {
                worldOverlay.Hide();
                AppDiagnostics.Write("world-overlay-hidden", !showWorldRoute.Checked ? "rota no cenário desativada"
                    : !drawRoute ? "nenhuma rota disponível" : "painel de combinações aberto");
            }
            if (!map.IsVisible || !float.IsFinite(map.Zoom) || map.Zoom <= 0 ||
                !float.IsFinite(p.X) || !float.IsFinite(p.Y)) { overlay.Hide(); return; }
            if (overlay.Bounds != rect) overlay.Bounds = rect;
            AppDiagnostics.Write("overlay", "map");
            overlay.SetRoute(route, snapshot.DetonatorGrid, snapshot.AutoRadiusGrid, p, map,
                (float)offsetX.Value, (float)offsetY.Value, (float)scale.Value / 100f,
                showMapPrices.Checked ? priceMarkers : Array.Empty<OverlayPriceMarker>(), routeDisplay.NeedsRecalculation, routeNeedsReposition,
                routeNeedsReposition?1:snapshot.KnownPlacedCount+1,detailedOverlay.Checked);
            if (!overlay.Visible) { overlay.Show(); WindowNative.EnsureTopmost(overlay); overlay.Update(); }
            worldOverlay.Hide();
            overlay.Invalidate();
            routeFrame.Confirm(now);
        }
        catch (Exception ex)
        {
            RetainRouteFrame(Environment.TickCount64, "falha temporária ao desenhar"); combinationOverlay.Hide();
            worldStatus.Text = "Erro no overlay: " + ex.Message;
            AppDiagnostics.Write("overlay-error", ex.ToString());
        }
    }

    void HideRouteOverlays(string reason = "desconectado")
    {
        routeFrame.Reset(); overlay.Hide(); worldOverlay.Hide();
        AppDiagnostics.Write("overlay-hidden", reason);
    }

    void RetainRouteFrame(long now, string reason)
    {
        if (!routeFrame.CanRetain(now)) { overlay.Hide(); worldOverlay.Hide(); }
        worldStatus.Text = "Recuperando overlay: " + reason;
        AppDiagnostics.Write("overlay-recovery", reason);
    }

    void DrawCombination(nint ingame, nint currentArea, Rectangle rect)
    {
        if (runeforge is null) { combinationOverlay.Hide(); return; }
        var rows = runeforge.ReadRewards(ingame, rect.Width, rect.Height);
        if (!runeforge.PanelOpen || rows.Count == 0)
        {
            combinationOverlay.Hide();
            combinationStatus.Text = "Combinação: abra Runeshape Combinations no jogo para ver a sugestão.";
            return;
        }
        bool priced = marketEnabled && marketReady;
        var weights = CurrentRuneWeights();
        int areaLevel = live?.AreaLevel(currentArea) ?? 0;
        var candidates=cachedMonoliths.Values.Select(entry => (Id:entry.Target.Id,State:entry.State, Offers:RuneMonolithCatalog.Instance.Offers(
            entry.State.AnchorIdx,entry.State.AnchorPos,entry.State.HoleCount,entry.State.IsUnique,areaLevel)
                .Concat(entry.State.IsCorrupted?RuneMonolithCatalog.Instance.Offers(entry.State,areaLevel):Array.Empty<RuneMonolithCatalog.Offer>()).Distinct().ToArray()))
            .Where(candidate => (rows[0].GuaranteedMask==0 || candidate.State.GuaranteedMask==rows[0].GuaranteedMask) &&
                rows.All(row=>candidate.Offers.Any(offer=>offer.DisplayName.Equals(row.Name,StringComparison.OrdinalIgnoreCase) && offer.Count==row.Count)))
            .ToArray();
        bool matched=candidates.Length>0 && candidates.Select(c=>(c.State.HoleCount,c.State.AnchorIdx,c.State.AnchorPos,c.State.IsUnique,c.State.IsCorrupted,c.State.FixedRecipeRunes,c.State.FixedRecipeId)).Distinct().Count()==1;
        if(matched && candidates[0].State.IsCorrupted)
        {
            var state=candidates[0].State;
            var fixedOffers=RuneMonolithCatalog.Instance.Offers(state,areaLevel);
            string fixedMessage="Já corrompido — receita fixa não identificada";
            var rowToMark=rows[0]; bool highlight=false;
            if(fixedOffers.Count==1)
            {
                var offer=fixedOffers[0];
                var fixedChoice=ExpeditionRunePriority.Choose(fixedOffers,weights,state.HoleCount,guaranteedMask:state.GuaranteedMask);
                fixedMessage=$"Receita fixa: {offer.Count}x {offer.DisplayName}\nJá corrompido • "+
                    (fixedChoice.VerifiedSlot?"Garantida: ":"Runa estimada: ")+fixedChoice.Rune;
                if(ExpeditionRunePriority.Preference(offer,weights,lootWeights.BlockedRunes).Blocked)fixedMessage="Já corrompido — receita fixa bloqueada: evitar";
                foreach(var visibleRow in rows)
                    if(visibleRow.Name.Equals(offer.DisplayName,StringComparison.OrdinalIgnoreCase) && visibleRow.Count==offer.Count)
                    { rowToMark=visibleRow; highlight=true; break; }
            }
            combinationStatus.Text=fixedMessage.Replace('\n',' ');
            combinationOverlay.Bounds=rect;
            combinationOverlay.SetChoice(rowToMark,rows.Max(r=>r.Y+r.H),fixedMessage,false,false,highlight);
            if(!combinationOverlay.Visible)combinationOverlay.Show();
            return;
        }
        if(!matched && (candidates.Any(c=>c.State.IsCorrupted) || rows[0].GuaranteedMask!=0 &&
            cachedMonoliths.Values.Any(entry=>entry.State.IsCorrupted && entry.State.GuaranteedMask==rows[0].GuaranteedMask)))
        {
            combinationOverlay.Hide(); combinationStatus.Text="Remnant não identificado com segurança; consulte a receita fixa na tabela."; return;
        }
        var previousChances=matched && candidates.Select(c=>c.Id).Distinct().Count()==1
            ? PlannedDecision(candidates[0].Id)?.PreviousRuneChances:null;
        IReadOnlyList<RuneMonolithCatalog.Offer> Recipes(Poe2Runeforge.RuneReward row) => matched
            ? candidates[0].Offers.Where(offer=>offer.DisplayName.Equals(row.Name,StringComparison.OrdinalIgnoreCase) && offer.Count==row.Count).ToArray()
            : RuneMonolithCatalog.Instance.RecipesForReward(row.Name,row.Count,areaLevel);
        var choice = RuneshapeRecommendation.Choose(rows, priced ? market.UnitEx : null, weights,Recipes,
            priced && marketRate > 0 ? (double)priceWeight.Value / marketRate : 0,lootWeights.BlockedRunes,previousChances);
        bool allBlocked=rows.All(row=>Recipes(row) is {Count:>0} offers && offers.All(offer=>ExpeditionRunePriority.Preference(offer,weights,lootWeights.BlockedRunes).Blocked));
        var advice=ExpeditionCorruption.Assess(choice,matched?candidates[0].State.HoleCount:0,(double)corruptionMinimum.Value,
            marketEnabled,marketRate,matched,allBlocked);
        bool corrupt=advice.Suggest;
        if(choice is null && !corrupt)
        {
            combinationOverlay.Hide();
            combinationStatus.Text="Combinação: "+advice.Reason;
            return;
        }
        var reward=rows[choice?.RowIndex ?? 0];
        string message=corrupt ? "CORROMPER / RERROLAR (se disponível)\n"+advice.Reason
            : $"Escolher {reward.Count}x {reward.Name}\n"+
                (choice!.GuaranteedRune?"Garantida: ":"Candidata: ")+(choice.Rune.Length>0?choice.Rune:"não confirmada");
        if(!corrupt && choice!.RuneWeight<=.000001 && previousChances?.GetValueOrDefault(choice.Rune)>=1)
            message=$"Escolher {reward.Count}x {reward.Name}\n{choice.Rune}: já propagada na rota; sem bônus repetido";
        if(!corrupt && choice!.Exalted>0)message+=" • "+FormatPrice(choice.Exalted);
        if(detailedOverlay.Checked && choice is not null)
            message+=$"\nScore {choice.Score:0.#} • {advice.Reason}\nReceita: {choice.RecipeRunes}";
        combinationStatus.Text="Combinação: "+message.Replace('\n',' ');
        combinationOverlay.Bounds=rect;
        combinationOverlay.SetChoice(reward,rows.Max(r=>r.Y+r.H),message,
            choice?.GuaranteedRune==true && choice.UnknownRuneCount==0,corrupt);
        if (!combinationOverlay.Visible) combinationOverlay.Show();
    }

    async Task CheckUpdatesAsync()
    {
        if (checkingUpdate || closing || stagedUpdate is not null) return;
        checkingUpdate = true; updateButton.Enabled = false;
        try
        {
            updateStatus.Text = "Verificando GitHub…";
            var release = await GitHubUpdates.CheckAsync(updateCancellation.Token);
            if (release is null) { updateStatus.Text = $"v{GitHubUpdates.VersionLabel} atualizada"; return; }
            updateStatus.Text = $"Baixando v{release.Version.ToString(3)}…";
            stagedUpdate = await GitHubUpdates.DownloadAsync(release, updateCancellation.Token);
            stagedDigest = release.Sha256;
            updateStatus.Text = "Atualização pronta; será instalada ao fechar.";
            updateButton.Text = "Atualizar e reiniciar";
            // Never interrupt an attached expedition. At startup an idle app updates automatically.
            if (process is null && !closing) Close();
        }
        catch (OperationCanceledException) { if (!closing) updateStatus.Text = "Verificação adiada; tente novamente."; }
        catch (Exception ex)
        {
            if (!closing) updateStatus.Text = "GitHub indisponível; tente verificar novamente.";
            AppDiagnostics.Write("update", ex.Message);
        }
        finally { checkingUpdate = false; if (!closing) updateButton.Enabled = true; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        updateTimer.Stop(); updateCancellation.Cancel();
        closing = true; scanTimer.Stop(); drawTimer.Stop(); Disconnect(); overlay.Dispose(); combinationOverlay.Dispose(); worldOverlay.Dispose();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        if (stagedUpdate is null || stagedDigest is null || Environment.ProcessPath is null) return;
        try { UpdateInstaller.Start(stagedUpdate, Environment.ProcessPath, stagedDigest); }
        catch (Exception ex) { AppDiagnostics.Write("update-start", ex.Message); MessageBox.Show("Atualização pendente: " + ex.Message); }
    }
}

internal readonly record struct OverlayPriceMarker(Vec Grid, string Text, bool Known, bool HighValue, bool HasRoute, bool Included, bool Corrupt = false, bool SpecialPriority = false, bool Avoid = false);

internal sealed class RouteOverlay : Form
{
    ExpeditionPlanner.PlanResult? route;
    IReadOnlyList<OverlayPriceMarker> prices = Array.Empty<OverlayPriceMarker>();
    Vec start, player;
    float radius, x, y, zoom;
    bool preview, reposition, detailed;
    int nextStep=1;

    public RouteOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; TopMost = true;
        BackColor = Color.Fuchsia; TransparencyKey = Color.Fuchsia;
        DoubleBuffered = true; StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x20 | 0x08000000; return cp; }
    }

    public void SetRoute(ExpeditionPlanner.PlanResult? plan, Vec start, float radius, Vec player, Poe2Live.MapUi map,
        float offsetX, float offsetY, float scale, IReadOnlyList<OverlayPriceMarker> markers, bool isPreview, bool requiresReposition, int nextIndex, bool detailedMode)
    {
        preview = isPreview; reposition = requiresReposition;
        nextStep=nextIndex; detailed=detailedMode;
        prices = markers;
        route = plan; this.start = start; this.radius = radius; this.player = player;
        x = ClientSize.Width * 0.5f + map.ShiftX + offsetX;
        y = ClientSize.Height * 0.5f + map.ShiftY - 20f + offsetY;
        zoom = map.Zoom * ClientSize.Height / 677f * scale;
    }

    PointF Project(Vec grid)
    {
        var d = grid - player;
        var md = MapProjection.GridDeltaToMapDelta(new POE2Radar.Core.Game.Vector2 { X = d.X, Y = d.Y }, zoom);
        return new(x + md.X, y + md.Y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (route is null && prices.Count == 0) return;
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pathPen = new Pen(preview ? Color.Gray : Color.OrangeRed, 2) { DashStyle = preview ? DashStyle.Dash : DashStyle.Solid };
        using var circlePen = new Pen(preview ? Color.Gray : Color.MediumOrchid, 2);
        using var warningPen = new Pen(Color.Red, 3);
        using var textBrush = new SolidBrush(Color.White);
        using var backing = new SolidBrush(Color.FromArgb(30, 25, 25));
        using var labelFont = new Font("Segoe UI", 11, FontStyle.Bold);
        string notice = OverlayRouteNotice.Text(preview, reposition);
        if (notice.Length > 0)
        {
            var noticeSize = g.MeasureString(notice, labelFont);
            float noticeX = Math.Max(8, (ClientSize.Width - noticeSize.Width) / 2);
            g.FillRectangle(backing, noticeX - 5, 80, noticeSize.Width + 10, noticeSize.Height + 8);
            g.DrawString(notice, labelFont, textBrush, noticeX, 84);
        }
        var prev = Project(start);
        foreach (var step in OverlayRouteWindow.Select(route?.Steps ?? Array.Empty<ExpeditionPlanner.PlannedStep>(),nextStep,detailed))
        {
            var center = Project(step.Grid);
            var points = Enumerable.Range(0, 48).Select(i =>
            {
                float a = i * 2 * MathF.PI / 48;
                return Project(step.Grid + new Vec(MathF.Cos(a), MathF.Sin(a)) * radius);
            }).ToArray();
            if (step.LinkPath is { Count: > 1 } link)
            {
                var previousPoint=Project(link[0]);
                foreach (var grid in link.Skip(1)) { var point=Project(grid); g.DrawLine(pathPen,previousPoint,point); previousPoint=point; }
            }
            else g.DrawLine(pathPen, prev, center);
            if(detailed || step.Index==nextStep) g.DrawPolygon(circlePen, points);
            string n = preview ? "Prévia " + step.Index : step.Index.ToString();
            var size = g.MeasureString(n, labelFont);
            g.FillRectangle(backing, center.X - size.Width / 2, center.Y - size.Height / 2, size.Width, size.Height);
            g.DrawString(n, labelFont, textBrush, center.X - size.Width / 2, center.Y - size.Height / 2);
            prev = center;
        }
        foreach (var warning in (route?.WarningRemnants ?? Array.Empty<ExpeditionPlanner.WarningPin>()).Where(w=>detailed || Vec.DistanceSquared(w.Grid,player)<200*200))
        {
            var p = Project(warning.Grid);
            g.DrawLine(warningPen, p.X - 7, p.Y - 7, p.X + 7, p.Y + 7);
            g.DrawLine(warningPen, p.X - 7, p.Y + 7, p.X + 7, p.Y - 7);
        }

        // Prices are anchored immediately above the corresponding monolith, independent of path.
        // Shift labels vertically just enough to avoid overlapping nearby prices.
        using var neutral = new SolidBrush(Color.Gainsboro);
        using var included = new SolidBrush(Color.LightGreen);
        using var omittedHigh = new SolidBrush(Color.OrangeRed);
        using var valuable = new SolidBrush(Color.Gold);
        using var markerPen = new Pen(Color.DarkGoldenrod, 1.2f);
        var used = new List<RectangleF>(prices.Count);
        using var priceFont = new Font("Segoe UI", detailed ? 11 : 9, FontStyle.Bold);
        foreach (var marker in prices.OrderByDescending(m => m.SpecialPriority).ThenByDescending(m => m.Corrupt)
            .ThenBy(m=>Vec.DistanceSquared(m.Grid,player)))
        {
            var point = Project(marker.Grid);
            if (point.X < 0 || point.X > ClientSize.Width || point.Y < 0 || point.Y > ClientSize.Height) continue;
            var size = g.MeasureString(marker.Text, priceFont);
            var box = new RectangleF(point.X - size.Width / 2 - 4, point.Y - size.Height - 12, size.Width + 8, size.Height + 2);
            for (int attempt = 0; attempt < 5 && used.Any(r => r.IntersectsWith(box)); attempt++) box.Y -= box.Height + 2;
            if (box.Y < 0) box.Y = point.Y + 10;
            box.X = Math.Clamp(box.X, 0, Math.Max(0, ClientSize.Width - box.Width));
            used.Add(box);
            var ink = marker.Avoid ? omittedHigh : marker.SpecialPriority ? valuable : marker.Corrupt ? omittedHigh : !marker.Known ? neutral :
                marker.HasRoute && marker.Included ? included :
                marker.HighValue && marker.HasRoute ? omittedHigh :
                marker.HighValue ? valuable : neutral;
            g.DrawLine(markerPen, point, new PointF(box.X + box.Width / 2, box.Bottom));
            g.FillEllipse(ink, point.X - 2.5f, point.Y - 2.5f, 5, 5);
            g.FillRectangle(backing, box);
            g.DrawString(marker.Text, priceFont, ink, box.X + 4, box.Y + 1);
        }
    }
}

internal static class WindowNative
{
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Pos { public int X, Y; }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool ClientToScreen(nint hwnd, ref Pos point);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

    public static void EnsureTopmost(Form window)
    {
        if (!window.IsDisposed && window.IsHandleCreated && window.Visible)
            SetWindowPos(window.Handle, new nint(-1), 0, 0, 0, 0, 0x0013); // NOSIZE | NOMOVE | NOACTIVATE
    }

    public static bool ForegroundClient(int pid, out Rectangle result)
    {
        result = Rectangle.Empty;
        var hwnd = GetForegroundWindow();
        if (hwnd == 0) return false;
        GetWindowThreadProcessId(hwnd, out var actual);
        if (actual != (uint)pid || !GetClientRect(hwnd, out var r)) return false;
        var origin = new Pos();
        if (!ClientToScreen(hwnd, ref origin) || r.Right <= r.Left || r.Bottom <= r.Top) return false;
        result = new Rectangle(origin.X, origin.Y, r.Right - r.Left, r.Bottom - r.Top);
        return true;
    }
}
