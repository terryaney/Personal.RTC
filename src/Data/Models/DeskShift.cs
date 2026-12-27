namespace Rtc.Web.Data;

public class DeskShift : StaffLogEntry
{
	public TimeOnly TimeIn { get; set; }

	/// <summary>Null while the shift is open.</summary>
	public TimeOnly? TimeOut { get; set; }
}