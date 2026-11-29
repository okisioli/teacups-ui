namespace Okisioli.Teacups.UI.Core;

internal sealed class BuiltInDialog : IDialogViewModel
{
    public BuiltInDialog(string title, string message, Action<DialogBuilder>? configure)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);

        var builder = new DialogBuilder();
        configure?.Invoke(builder);

        Title = title;
        Message = message;
        InputText = builder.InitialInput;

        var buttons = new List<(DialogChoice Choice, string Label)>();
        if (builder.NeutralLabel is { } neutral)
            buttons.Add((DialogChoice.Neutral, neutral));
        if (builder.NegativeLabel is { } negative)
            buttons.Add((DialogChoice.Negative, negative));
        if (builder.PositiveLabel is { } positive)
            buttons.Add((DialogChoice.Positive, positive));
        if (buttons.Count == 0)
            buttons.Add((DialogChoice.Positive, "OK"));

        Buttons = buttons;
    }

    public string Title { get; }
    public string Message { get; }
    public string? InputText { get; set; }
    public IReadOnlyList<(DialogChoice Choice, string Label)> Buttons { get; }

    public event EventHandler<DialogResultEventArgs>? CloseRequested;

    public void Choose(DialogChoice choice) =>
        CloseRequested?.Invoke(this, new DialogResultEventArgs(new DialogResult(choice, InputText)));

    public DialogResult GetDismissedResult() => new(DialogChoice.Dismissed, InputText);
}
