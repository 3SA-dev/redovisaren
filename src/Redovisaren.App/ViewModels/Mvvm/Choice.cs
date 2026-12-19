namespace Redovisaren.App.ViewModels;

/// <summary>A value to choose in a list, with the Swedish name that the list shows.</summary>
public sealed record Choice<T>(T Value, string Name)
{
    /// <summary>The name, which a screen reader says for the choice, since it says what an item's text is.</summary>
    public override string ToString() => Name;
}
