namespace Rtc.Web.Data;

public class Pro
{
	public int Id { get; set; }
	public required string Slug { get; set; }
	public required string Name { get; set; }
	public string? Role { get; set; }
	public string? PhotoPath { get; set; }
	public string? Highlights { get; set; }
	public string? Bio { get; set; }
	public int Sort { get; set; }
	public bool Active { get; set; }
}
