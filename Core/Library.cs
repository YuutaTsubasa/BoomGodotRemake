namespace Boom.Core;

public sealed class Library(Saves saves, Func<Title, Course>? load = null)
{
    public Course Track { get; private set; } = Course.Practice();
    public Session Current { get; private set; } = Session.INITIAL;
    public event Action<Session>? Changed;

    public Run? Preview(int slot) => saves.Read(new(Current.Game, slot));

    public void Move(int direction) => _Publish(Current.Move(direction));

    public void Accept()
    {
        if (Current.Page == Page.ConfirmDelete)
            saves.Archive(Current.Key);

        var snapshot = Current.Page == Page.Slots ? saves.Read(Current.Key) : null;
        if (Current.Page == Page.Slots && load != null)
            Track = load(Current.Game);

        if (snapshot is { } run && (run.X < Track.Minimum || run.X > Track.Length || run.Checkpoint > Track.Length))
            throw new InvalidDataException("Saved position is outside this course.");

        _Publish(Current.Accept(snapshot));
    }

    public void RequestDelete()
    {
        if (Current.Page != Page.Slots || saves.Read(Current.Key) == null)
            return;

        _Publish(Current with { Page = Page.ConfirmDelete });
    }

    public void Tick(float axis, bool jump) => Tick(new Controls(axis, jump));

    public void Tick(Controls input)
    {
        if (Current.Page != Page.Playing)
            return;

        var run = Track.Step(Current.Run, input);
        if (run.X < Track.Length)
        {
            _Publish(Current.Enter(run, run.Phase));
            return;
        }

        const int NONE = 0;
        var best = run.Best == NONE ? run.Ticks : Math.Min(run.Best, run.Ticks);
        _Publish(Current.Enter(run with { Cleared = true, Best = best }, Page.Outro));
        Save();
    }

    public void Back()
    {
        Save();
        _Publish(Current.Back());
    }

    public void Save()
    {
        if (Current.Page < Page.Map)
            return;

        saves.Write(Current.Key, Current.Run);
    }

    private void _Publish(Session next)
    {
        if (next == Current)
            return;

        Current = next;
        Changed?.Invoke(next);
    }
}
