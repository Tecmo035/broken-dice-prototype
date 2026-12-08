using UnityEngine;

/// <summary>Lobideki Zindan Kapısı. E'ye basınca zindan seçim panelini açar.</summary>
public class DungeonEntrance : Interactable
{
    [SerializeField, Tooltip("Panel yoksa doğrudan koşu başlatacak zindan yöneticisi.")]
    private DungeonManager dungeon;

    public override string Prompt => "Zindan Kapısı";

    public override bool CanInteract
    {
        get
        {
            DungeonSelectPanel panel = DungeonSelectPanel.Instance;
            if (panel != null && panel.IsOpen) return false;
            if (dungeon != null) return !dungeon.InDungeon;
            return panel != null;
        }
    }

    public override void Interact(PlayerController player)
    {
        if (!CanInteract) return;

        DungeonSelectPanel panel = DungeonSelectPanel.Instance;
        if (panel != null)
        {
            panel.Open();
            return;
        }

        if (dungeon == null)
        {
            Say("Zindan yöneticisi bağlanmamış.", 2f);
            return;
        }

        dungeon.StartRun();
    }
}
