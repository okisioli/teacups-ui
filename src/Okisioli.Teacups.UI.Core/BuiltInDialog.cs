namespace Okisioli.Teacups.UI.Core;

internal sealed class BuiltInDialog : IDialogViewModel
{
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
        AlternativeLabel = builder.AlternativeLabel;
        CancelLabel = builder.CancelLabel;
        if (builder.ConfirmLabel is null && (HasAlternative || HasCancel))
            throw new ArgumentException("Configure a Confirm action when adding Cancel or Alternative.", nameof(configure));

        ConfirmLabel = builder.ConfirmLabel ?? "OK";
        EnterToConfirm = builder.EnterToConfirm;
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

    public string? AlternativeLabel { get; }
    public string? CancelLabel { get; }
    public string ConfirmLabel { get; }
    public bool HasAlternative => AlternativeLabel is not null;
    public bool HasCancel => CancelLabel is not null;
    public bool EnterToConfirm { get; }

    public event EventHandler<DialogResultEventArgs>? CloseRequested;

    public void Choose(DialogChoice choice) =>
        CloseRequested?.Invoke(this, new DialogResultEventArgs(new DialogResult(choice, InputText)));

    public DialogResult GetDismissedResult() => new(DialogChoice.Dismissed, InputText);

    public DialogResult GetBodyResult(DialogResult outcome) =>
        HasInput ? outcome with { InputText = InputText } : outcome;
}
