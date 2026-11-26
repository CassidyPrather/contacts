namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Contact tags, spelled the way VRChat spells its standard ones, so that the contacts any avatar
    /// already carries work on a check. A tag that VRChat has no word for is PascalCase like them.
    /// </summary>
    public static class SkillTags
    {
        // Traits VRChat documents for senders.
        public const string Fire = "Fire";
        public const string Hot = "Hot";
        public const string Cold = "Cold";
        public const string Freezer = "Freezer";
        public const string Wet = "Wet";
        public const string Water = "Water";
        public const string Wind = "Wind";
        public const string Damage = "Damage";
        public const string DamageBlunt = "DamageBlunt";
        public const string DamageSharp = "DamageSharp";
        public const string Weapon = "Weapon";
        public const string Shield = "Shield";
        public const string Ammunition = "Ammunition";
        public const string Projectile = "Projectile";
        public const string Consumable = "Consumable";
        public const string ConsumableFood = "ConsumableFood";
        public const string ConsumableDrink = "ConsumableDrink";
        public const string Brush = "Brush";
        public const string Dye = "Dye";

        // The senders VRChat puts on every avatar's body.
        public const string Head = "Head";
        public const string Torso = "Torso";
        public const string Hand = "Hand";
        public const string HandL = "HandL";
        public const string HandR = "HandR";
        public const string Foot = "Foot";
        public const string FootL = "FootL";
        public const string FootR = "FootR";
        public const string Finger = "Finger";
        public const string FingerL = "FingerL";
        public const string FingerR = "FingerR";

        // Ours: no standard word exists.
        public const string Technician = "Technician";
        public const string GameMaster = "GameMaster";

        /// <summary>
        /// A name in a check's tag table that starts with this is not a contact tag: it stands for
        /// another check being in a given range, and no contact can bring it.
        /// </summary>
        public const string SignalPrefix = "@";
    }
}
