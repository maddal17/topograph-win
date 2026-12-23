using System.Windows;
using System.Windows.Controls;
using Topograph.App.ViewModels;

namespace Topograph.App.Controls;

public partial class PlantUmlToolbarControl : UserControl
{
    private StudioViewModel? _vm;

    public PlantUmlToolbarControl()
    {
        InitializeComponent();
    }

    public void Bind(StudioViewModel viewModel)
    {
        _vm = viewModel;
    }

    private void ShowMenu(Button anchor, (string Header, string Snippet)[] items)
    {
        var menu = new ContextMenu();
        foreach (var (header, snippet) in items)
        {
            if (header == "-")
            {
                menu.Items.Add(new Separator());
                continue;
            }
            var mi = new MenuItem { Header = header };
            mi.Click += (_, _) => _vm?.InsertTextInEditor(snippet);
            menu.Items.Add(mi);
        }
        menu.PlacementTarget = anchor;
        menu.IsOpen = true;
    }

    private void OnActorClick(object sender, RoutedEventArgs e) =>
        ShowMenu(ActorBtn,
        [
            ("Actor", "actor \"User\" as user\n"),
            ("Participant", "participant \"Service\" as svc\n"),
            ("Boundary", "boundary \"Gateway\" as gw\n"),
            ("Database", "database \"PostgreSQL\" as db\n"),
            ("Queue", "queue \"Kafka\" as kafka\n")
        ]);

    private void OnFlowClick(object sender, RoutedEventArgs e) =>
        ShowMenu(FlowBtn,
        [
            ("alt / else / end", "alt Success\n  A -> B : Ok\nelse Error\n  A -> B : Retry\nend\n"),
            ("opt / end", "opt Optional\n  A -> B : Check\nend\n"),
            ("loop / end", "loop Retry\n  A -> B : Call\nend\n"),
            ("group / end", "group Phase\n  A -> B : Step\nend\n"),
            ("-", ""),
            ("== Section ==", "== Section ==\n")
        ]);

    private void OnNoteClick(object sender, RoutedEventArgs e) =>
        ShowMenu(NoteBtn,
        [
            ("Note Right", "note right: Details\n"),
            ("Note Left", "note left: Details\n"),
            ("Note Over", "note over A, B\n  Notes\nend note\n")
        ]);

    private void OnC4Click(object sender, RoutedEventArgs e) =>
        ShowMenu(C4Btn,
        [
            ("Person", "Person(user, \"User\", \"Role description\")\n"),
            ("System", "System(sys, \"System\", \"Core system\")\n"),
            ("Container", "Container(api, \"API\", \"Service\", \"Handles requests\")\n"),
            ("Database", "ContainerDb(db, \"Database\", \"PostgreSQL\", \"Stores data\")\n"),
            ("Rel", "Rel(user, api, \"Calls\", \"HTTPS\")\n")
        ]);

    private void OnSmetanaClick(object sender, RoutedEventArgs e) => _vm?.InsertTextInEditor("!pragma layout smetana\n");
    private void OnDesignCodeClick(object sender, RoutedEventArgs e) => _vm?.ApplyWorkspaceDesignCodeToActive();
    private void OnCopyStandaloneClick(object sender, RoutedEventArgs e) => _vm?.CopyStandalonePlantUml();
}
