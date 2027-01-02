namespace LifeOs.Desktop.Live;

/// <summary>Where the web app shows an item, for what the strip opens in the browser.</summary>
internal static class WebPages
{
    /// <summary>A Task's own panel, where it's edited. It opens there whatever its status.</summary>
    public static Uri Task(Uri server, Guid task) => new(server, $"tasks?selected={task}");

    public static Uri InboxItem(Uri server, Guid item) => new(server, $"inbox?item={item}");

    /// <summary>What a link to one says it does.</summary>
    public static string Says(string title) => $"Open {title} in the browser";
}
