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

        _Publish(Current with { Run = Current.Run.Step(axis, jump) });
    }

    public void Back()
    {
        Save();
        _Publish(Current.Back());
    }

    public void Save()
    {
        if (Current.Page != Page.Playing)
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
