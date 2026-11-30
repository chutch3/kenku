using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace API.Schema.NotificationsContext.NotificationConnectors;

[PrimaryKey("Name")]
public class NotificationConnector(string name, string url, Dictionary<string, string> headers, string httpMethod, string body)
{
    [StringLength(64)] public string Name { get; init; } = name;
    
    [StringLength(2048)] [Url] public string Url { get; internal set; } = url;

    [Required] public Dictionary<string, string> Headers { get; internal set; } = headers;

    [StringLength(8)] public string HttpMethod { get; internal set; } = httpMethod;

    [StringLength(4096)] public string Body { get; internal set; } = body;

    /// <summary>
    /// EF ONLY!!! EF Core's ConstructorBindingConvention cannot bind a
    /// <c>Dictionary&lt;string,string&gt;</c> parameter, so we provide an alternate constructor with
    /// only scalar parameters for EF to materialise rows. Headers is set via its property setter.
    /// </summary>
    internal NotificationConnector(string name, string url, string httpMethod, string body)
        : this(name, url, new Dictionary<string, string>(), httpMethod, body) { }

    public override string ToString() => $"{GetType().Name} {Name}";
}
