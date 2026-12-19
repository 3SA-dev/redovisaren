using Redovisaren.App;

namespace Redovisaren.Screenshots;

/// <summary>
/// The question before changes that are not saved are lost, never shown. It gives the answer that a step expects to
/// give, and stops the tool when the program asks without a step expecting it, so that a page that takes a saved form
/// for a changed one is caught as well as a page that asks too seldom.
/// </summary>
internal sealed class ScriptedQuestion : IUnsavedChangesQuestion
{
    private (bool GoOn, string Page, Leaving Leaving)? _expected;

    /// <summary>The window of the last question, for a screenshot.</summary>
    public UnsavedChangesWindow? Window { get; private set; }

    /// <summary>
    /// Takes a step that must ask once about changes under a page, and answers with whether to go on and lose them.
    /// Stops the tool unless the step asks.
    /// </summary>
    /// <returns>What the step returns.</returns>
    public T Answer<T>(bool goOn, string page, Leaving leaving, Func<T> step)
    {
        _expected = (goOn, page, leaving);
        var result = step();
        if (_expected is not null)
        {
            throw new InvalidOperationException($"The program did not ask about changes under {page} ({leaving}).");
        }

        return result;
    }

    /// <summary>The same for a step that returns nothing, such as a command.</summary>
    public void Answer(bool goOn, string page, Leaving leaving, Action step) =>
        Answer(goOn, page, leaving, () =>
        {
            step();
            return true;
        });

    public bool MayLose(string page, Leaving leaving, string? whatStays)
    {
        if (_expected is not { } expected || (expected.Page, expected.Leaving) != (page, leaving))
        {
            throw new InvalidOperationException($"The program asked about changes under {page} ({leaving}) that no step expects.");
        }

        _expected = null;
        Window = new UnsavedChangesWindow(page, leaving, whatStays);
        return expected.GoOn;
    }
}
