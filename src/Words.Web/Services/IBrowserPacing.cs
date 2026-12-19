namespace Words.Web.Services;

/// <summary>
/// Gives the browser its turn. Everything here shares one thread with the page, so whatever
/// should be seen before a slow step has to be painted first.
/// </summary>
public interface IBrowserPacing
{
    /// <summary>Completes once whatever has been rendered is on screen.</summary>
    Task PaintAsync();

    /// <summary>Lets waiting clicks, keys and painting happen before carrying on.</summary>
    Task YieldAsync();
}
