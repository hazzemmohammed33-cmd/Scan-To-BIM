namespace ScanToBIMStudio.ScanToBim
{
    public static class RevitTypeAliasPolicy
    {
        public const string BasicWall = "Basic Wall";
        public const string GenericFloor = "Generic Floor";
        public const string GenericCeiling = "Generic Ceiling";

        public static bool IsDefaultAlias(string action, string? requestedName)
        {
            return action switch
            {
                "create_wall" => EqualsAlias(requestedName, BasicWall),
                "create_floor" => EqualsAlias(requestedName, GenericFloor),
                "create_ceiling" => EqualsAlias(requestedName, GenericCeiling),
                _ => false
            };
        }

        private static bool EqualsAlias(string? value, string alias)
        {
            return string.Equals(
                value,
                alias,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
