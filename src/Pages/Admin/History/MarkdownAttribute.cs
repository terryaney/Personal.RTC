namespace Rtc.Web.Pages.Admin.History;

/// <summary>Marks an Input property whose column holds staff text (markdown); History shows it as Before and After text with a preview.</summary>
[AttributeUsage( AttributeTargets.Property )]
public sealed class MarkdownAttribute : Attribute;
