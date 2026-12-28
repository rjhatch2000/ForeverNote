using System;
using System.Collections.Generic;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// What a page or the browser plugin has to show now, and when it has to ask again
    /// </summary>
    /// <param name="NextInMilliseconds">Not the time itself: the clock of the browser can be different</param>
    public record RingingAlerts(double? NextInMilliseconds, IReadOnlyList<RingingAlert> Alerts);

    /// <param name="Ring">Which time it went off: a number as text, because JavaScript would round it</param>
    public record RingingAlert(string Id, string Ring, string NoteId, string Title, string Message, DateTime Time, bool IsShown, string EmailError);
}
