namespace Rtc.Web.Data;

public enum ProgramGroup { Junior, Adult, Senior }

public class ProgramFamily
{
	public int Id { get; set; }
	public required string Code { get; set; }
	public ProgramGroup Group { get; set; }
	public int Sort { get; set; }
}
