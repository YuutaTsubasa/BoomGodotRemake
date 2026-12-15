namespace Boom.Core;

public sealed class Library(Saves saves)
{
    public Session Current { get; private set; } = Session.INITIAL;
    public event Action<Session>? Changed;

    public Run? Preview(int slot) => saves.Read(new(Current.Game, slot));

    public void Move(int direction) => _Publish(Current.Move(direction));

    public void Accept()
    {
        if (Current.Page == Page.ConfirmDelete)
            saves.Archive(Current.Key);

        var snapshot = Current.Page == Page.Slots ? saves.Read(Current.Key) : null;
        _Publish(Current.Accept(snapshot));
    }

    public void RequestDelete()
    {
        if (Current.Page != Page.Slots || saves.Read(Current.Key) == null)
            return;

        _Publish(Current with { Page = Page.ConfirmDelete });
    }

    public void Tick(float axis, bool jump)
    {
        if (Current.Page != Page.Playing)
            return;

        var run = Current.Run.Step(axis, jump);
        if (run.X < Run.END)
        {
            _Publish(Current with { Run = run });
            return;
        }

        _Publish(Current.Enter(run with { Cleared = true }, Page.Outro));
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
