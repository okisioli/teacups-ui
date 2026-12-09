namespace Okisioli.Teacups.UI.Core;

internal sealed class BuiltInDialog
{
    private bool accepting;

    public BuiltInDialog(string title, Action<DialogBuilder>? configure)
    {
        ArgumentNullException.ThrowIfNull(title);

        var builder = new DialogBuilder();
        configure?.Invoke(builder);

        Title = title;
        Message = builder.MessageText;
        Body = builder.Body;
        HasInput = builder.InitialInput is not null;
        InputText = builder.InitialInput;
        NeutralLabel = builder.NeutralLabel;
        NegativeLabel = builder.NegativeLabel;
        PositiveLabel = HasNeutral || HasNegative ? builder.PositiveLabel : builder.PositiveLabel ?? "OK";
    }

    public string Title { get; }
    public string? Message { get; }
    public bool HasBody => Body is not null;
    public bool HasMessage => !string.IsNullOrEmpty(Message);
    public (Type Type, Func<object> Create, IDialogViewModel ViewModel)? Body { get; }
    public bool HasInput { get; }
    public string? InputText
    {
        get;
        set => field = HasInput ? value ?? string.Empty : null;
    }

    public string? NeutralLabel { get; }
    public string? NegativeLabel { get; }
    public string? PositiveLabel { get; }
    public bool HasNeutral => NeutralLabel is not null;
    public bool HasNegative => NegativeLabel is not null;
    public bool HasPositive => PositiveLabel is not null;

    public TaskCompletionSource<DialogResult> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task ChooseAsync(DialogChoice choice)
    {
        if (Completion.Task.IsCompleted)
            return;

        if (choice == DialogChoice.Positive && Body?.ViewModel is IValidatingDialogViewModel validator)
        {
            if (accepting)
                return;

            accepting = true;
            try
            {
                if (!await validator.TryAcceptAsync())
                    return;
            }
            catch (Exception error)
            {
                Completion.TrySetException(error);
                return;
            }
            finally
            {
                accepting = false;
            }
        }

        Completion.TrySetResult(new DialogResult(choice, InputText));
    }

    public DialogResult GetDismissedResult() => new(DialogChoice.Dismissed, InputText);

    public DialogResult GetBodyResult(DialogResult outcome) =>
        HasInput ? outcome with { InputText = InputText } : outcome;
}
