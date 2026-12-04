using System.Reflection;
using System.Runtime.InteropServices;
using Companion;

namespace OpenCalendarCompanion;

static class Program
{
    [STAThread]
    static void Main()
    {
        var app = new AppInfo("OpenCalendarCompanion", "Open Calendar Companion", "Open calendar",
            "https://outlook.office.com/calendar/view/day", Keys.C, Assembly.GetExecutingAssembly());
        CompanionApp.Run(app, (popup, tokens) =>
        {
            var source = new OutlookRestSource(tokens);
            popup.AppMessage = async (type, m) =>
            {
                switch (type)
                {
                    case "load":
                        var id = m.GetProperty("id").GetInt32();
                        try
                        {
                            var data = await source.GetAsync(DateTime.Parse(PopupForm.Str(m, "start")), DateTime.Parse(PopupForm.Str(m, "end")));
                            popup.Post(new { type = "data", id, data.Events, data.Categories });
                        }
                        catch (Exception ex)
                        {
                            popup.Post(new { type = "error", id, message = ex.Message });
                        }
                        break;
                    case "openEvent":
                        var webLink = PopupForm.Str(m, "webLink");
                        try
                        {
                            OutlookClassic.Open(PopupForm.Str(m, "subject"), PopupForm.Str(m, "start"),
                                PopupForm.Str(m, "end"), m.GetProperty("isAllDay").GetBoolean());
                        }
                        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or FormatException)
                        {
                            if (!string.IsNullOrEmpty(webLink)) PopupForm.OpenUrl(webLink);
                            else MessageBox.Show(ex.Message, app.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        break;
                    case "newEvent":
                        if (m.TryGetProperty("classic", out var classic) && classic.GetBoolean())
                        {
                            try { OutlookClassic.NewEvent(); break; }
                            catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
                        }
                        PopupForm.OpenUrl("https://outlook.office.com/calendar/deeplink/compose");
                        break;
                }
            };
        });
    }
}
