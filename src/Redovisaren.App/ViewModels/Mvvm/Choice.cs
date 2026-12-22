namespace Redovisaren.App.ViewModels;

/// <summary>
/// A value to choose in a list, with the Swedish name that the list shows. A record, so that a list that is made again
/// keeps what is chosen in it: WPF looks for the chosen item in the new list with Equals, which for a record compares
/// the value and the name.
/// </summary>
public sealed record Choice<T>(T Value, string Name)
{
    /// <summary>The name, which a screen reader says for the choice, since it says what an item's text is.</summary>
    public override string ToString() => Name;
}
