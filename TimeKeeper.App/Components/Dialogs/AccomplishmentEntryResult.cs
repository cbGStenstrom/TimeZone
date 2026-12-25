namespace TimeKeeper.App.Components.Dialogs;

/// <summary>
///  The outcome of an <see cref="AccomplishmentEntryDialog"/> that offers the End Work choice.
/// </summary>
/// <param name="Accomplishment">
///  The accomplishment the user entered.</param>
/// <param name="EndWork">
///  <see langword="true"/> to end the running time entry; <see langword="false"/> to keep it open.</param>
public sealed record AccomplishmentEntryResult(string Accomplishment, bool EndWork);
