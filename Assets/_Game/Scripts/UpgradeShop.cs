using UnityEngine;

/// <summary>
/// Gear upgrades bought with salvage (brief M4). Shown on the mission end screen: press 1-5 to buy.
/// Upgrades are saved and applied to the player's gear when a mission starts. Gear settings
/// assets are copied first, so the project's tuning assets are never changed.
/// Added automatically by GameBootstrap.
/// </summary>
public class UpgradeShop : MonoBehaviour
{
    public const int MaxLevel = 5;

    struct Upgrade
    {
        public string name, effect;
        public System.Func<SaveSystem.SaveData, int> get;
        public System.Action<SaveSystem.SaveData> raise;
    }

    static readonly Upgrade[] Upgrades =
    {
        new Upgrade { name = "Gas Tanks", effect = "+15% gas capacity", get = d => d.gasTankLevel, raise = d => d.gasTankLevel++ },
        new Upgrade { name = "Tempered Blades", effect = "+20% blade durability, +1 spare", get = d => d.bladeLevel, raise = d => d.bladeLevel++ },
        new Upgrade { name = "Long Cables", effect = "+8% hook range", get = d => d.hookLevel, raise = d => d.hookLevel++ },
        new Upgrade { name = "Fast Winch", effect = "+10% reel speed", get = d => d.reelLevel, raise = d => d.reelLevel++ },
        new Upgrade { name = "Thrusters", effect = "+8% boost power", get = d => d.thrusterLevel, raise = d => d.thrusterLevel++ },
    };

    MissionDirector mission;
    string message = "";
    float messageTimer;

    public static int Cost(int level) => 60 * (level + 1);

    void Start()
    {
        mission = FindFirstObjectByType<MissionDirector>();
        ApplyToPlayer();
    }

    /// <summary>Apply saved upgrade levels to the player's gear.</summary>
    void ApplyToPlayer()
    {
        var d = SaveSystem.Data;
        var player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;

        var gas = player.GetComponent<GasTank>();
        if (gas != null) { gas.capacity *= 1f + 0.15f * d.gasTankLevel; gas.Refill(gas.capacity); }

        var thrusters = player.GetComponent<GasThrusters>();
        if (thrusters != null) thrusters.thrustAcceleration *= 1f + 0.08f * d.thrusterLevel;

        var blades = player.GetComponent<Blades>();
        if (blades != null)
        {
            blades.maxDurability *= 1f + 0.2f * d.bladeLevel;
            blades.maxSpareBlades += d.bladeLevel;
            blades.ResetBlades();
        }

        // Both hooks share one settings asset: copy it once, then upgrade the copy.
        GrappleHook[] hooks = player.GetComponentsInChildren<GrappleHook>();
        if (hooks.Length > 0 && hooks[0].settings != null && (d.hookLevel > 0 || d.reelLevel > 0))
        {
            GrappleSettings copy = Instantiate(hooks[0].settings);
            copy.maxRange *= 1f + 0.08f * d.hookLevel;
            copy.autoReelSpeed *= 1f + 0.1f * d.reelLevel;
            copy.boostReelSpeed *= 1f + 0.1f * d.reelLevel;
            foreach (GrappleHook h in hooks) h.settings = copy;
        }
    }

    void Update()
    {
        messageTimer -= Time.unscaledDeltaTime;
        if (mission == null || !(mission.Won || mission.Lost)) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        for (int i = 0; i < Upgrades.Length; i++)
        {
            bool pressed = i switch
            {
                0 => kb.digit1Key.wasPressedThisFrame,
                1 => kb.digit2Key.wasPressedThisFrame,
                2 => kb.digit3Key.wasPressedThisFrame,
                3 => kb.digit4Key.wasPressedThisFrame,
                _ => kb.digit5Key.wasPressedThisFrame,
            };
            if (pressed) Buy(i);
        }
    }

    void Buy(int i)
    {
        var d = SaveSystem.Data;
        int level = Upgrades[i].get(d);
        if (level >= MaxLevel) { Say($"{Upgrades[i].name} is maxed out"); return; }
        int cost = Cost(level);
        if (d.salvage < cost) { Say($"Need {cost} salvage"); return; }
        d.salvage -= cost;
        Upgrades[i].raise(d);
        SaveSystem.Save();
        SoundFX.Play(SoundFX.Clip.Clank, transform.position, 0.6f, 1.2f, false);
        Say($"Bought {Upgrades[i].name} (level {level + 1}); applies next mission");
    }

    void Say(string m) { message = m; messageTimer = 2.5f; }

    void OnGUI()
    {
        if (mission == null || !(mission.Won || mission.Lost)) return;
        var d = SaveSystem.Data;
        float w = 460f, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.32f + 340f;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        GUI.Label(new Rect(x, y, w, 22f), $"UPGRADES  (salvage: {d.salvage})", new GUIStyle(style) { fontStyle = FontStyle.Bold });
        for (int i = 0; i < Upgrades.Length; i++)
        {
            int level = Upgrades[i].get(d);
            string cost = level >= MaxLevel ? "MAX" : Cost(level).ToString();
            GUI.Label(new Rect(x, y + 24f + i * 21f, w, 21f), $"[{i + 1}] {Upgrades[i].name}  Lv {level}/{MaxLevel}  ({Upgrades[i].effect})  Cost: {cost}", style);
        }
        if (messageTimer > 0f)
            GUI.Label(new Rect(x, y + 24f + Upgrades.Length * 21f + 6f, w, 22f), message, new GUIStyle(style) { fontStyle = FontStyle.Bold });
    }
}
