namespace Boom.Core;

public enum Title { RiseOfLyric, ShatteredCrystal, FireAndIce }
public enum Page { Library, Start, Slots, ConfirmDelete, Map, Movie, Briefing, Playing, Outro, Results, Chase, Encounter }
[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct SaveKey(Title Game, int Slot);

public readonly record struct Session(Title Game, Page Page, int Slot, Run Run)
{
    public const int SLOTS = 3;
    private const int FIRST_SLOT = 0;
    private static readonly int COUNT = Enum.GetValues<Title>().Length;
    public static readonly Session INITIAL = new(Title.RiseOfLyric, Page.Library, FIRST_SLOT, Run.NEW);
    public SaveKey Key => new(Game, Slot);

    public Session Move(int direction) => Page switch
    {
        Page.Library => this with { Game = (Title)_Wrap((int)Game, direction, COUNT), Slot = FIRST_SLOT },
        Page.Slots => this with { Slot = _Wrap(Slot, direction, SLOTS) },
        _ => this
    };

    public Session Accept(Run? saved = null) => Page switch
    {
        Page.Library => this with { Page = Page.Start },
        Page.Start => this with { Page = Page.Slots },
        Page.Slots => _Resume(saved ?? Run.NEW),
        Page.Map => Enter(Run.NEW with { Cleared = Run.Cleared, Best = Run.Best }, Page.Movie),
        Page.Movie or Page.Chase or Page.Encounter => Enter(Run, Page.Playing),
        Page.Outro => Enter(Run, Page.Results),
        Page.Results => Enter(Run, Page.Map),
        Page.ConfirmDelete => this with { Page = Page.Slots },
        _ => this
    };

    private Session _Resume(Run saved) => saved.Phase switch
    {
        Page.Map when !saved.Cleared => Enter(saved, Page.Movie),
        Page.Briefing => Enter(saved, Page.Playing),
        _ => Enter(saved, saved.Phase)
    };

    public Session Enter(Run run, Page phase) => this with { Page = phase, Run = run with { Phase = phase } };

    public Session Back() => Page switch
    {
        Page.Slots => this with { Page = Page.Start },
        Page.ConfirmDelete => this with { Page = Page.Slots },
        _ => this with { Page = Page.Library, Run = Run.NEW }
    };

    private static int _Wrap(int value, int direction, int count) => (value + count + Math.Sign(direction)) % count;
}
