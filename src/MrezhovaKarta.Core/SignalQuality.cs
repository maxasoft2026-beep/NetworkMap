namespace MrezhovaKarta.Core;

public enum SignalLevel
{
    Excellent = 0, // над −50 dBm
    Good = 1,      // −50 … −65
    Weak = 2,      // −65 … −75
    Bad = 3,       // под −75
}

/// <summary>Signal strength in words (ПОУКИ R6.1). The dBm value is how the ACCESS POINT hears the device (R5.2).</summary>
public static class SignalQuality
{
    public static SignalLevel Of(int dbm) => dbm switch
    {
        > -50 => SignalLevel.Excellent,
        >= -65 => SignalLevel.Good,
        >= -75 => SignalLevel.Weak,
        _ => SignalLevel.Bad,
    };

    /// <summary>Resource key of the word in Lang\*.xaml.</summary>
    public static string LangKey(SignalLevel l) => l switch
    {
        SignalLevel.Excellent => "SigExcellent",
        SignalLevel.Good => "SigGood",
        SignalLevel.Weak => "SigWeak",
        _ => "SigBad",
    };
}
