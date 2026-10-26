namespace Haushalt.App.Services;

/// <summary>Sent after any write (booking, master data, restore). Views reload on their next appearance.</summary>
public sealed record DataChangedMessage;
