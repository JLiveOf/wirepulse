using System.Globalization;
namespace WirePulse;
public static class ClockText {
 public static string Format(DateTime time,bool hours24,CultureInfo? culture=null,bool seconds=false)=>time.ToString((hours24?"HH":"hh")+(seconds?":mm:ss":":mm")+(hours24?"":" tt"),culture??CultureInfo.CurrentCulture);
}
