using UnityEngine;

/// <summary>
/// What a passenger says while riding (a row of passenger_lines.csv), keyed by a delivery's
/// dialog_key. Lines may use {name} (the passenger) and {port} (where they're going). Kind and
/// playful; the dialog system (step 13) folds these in later.
/// </summary>
[CreateAssetMenu(fileName = "psl_new", menuName = "Content/Passenger Line")]
public class PassengerLineDefinition : ContentDefinition
{
    public enum Moment
    {
        /// <summary>Coming aboard.</summary>
        Boarding,
        /// <summary>Now and then during the trip.</summary>
        Chatter,
        /// <summary>On arrival.</summary>
        Thanks,
    }

    [Tooltip("A delivery's dialog_key (psg_person, psg_cat, psg_outlaw...).")]
    public string dialogKey = "";
    public Moment moment;
    [Tooltip("Variations; one is picked at random.")]
    public string[] lines = new string[0];

    /// <summary>A random line with its tokens filled in, or empty.</summary>
    public string Pick(System.Random rng, string name, string port)
    {
        if (lines == null || lines.Length == 0)
            return "";
        return lines[rng.Next(lines.Length)].Replace("{name}", name ?? "").Replace("{port}", port ?? "");
    }
}
