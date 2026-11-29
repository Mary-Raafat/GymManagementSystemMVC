namespace GymManagementSystem.DAL.Identity
{
    public static class AppRoles
    {
        public const string Admin = "Admin";
        public const string Trainer = "Trainer";
        public const string Member = "Member";

        public static readonly string[] All = [Admin, Trainer, Member];
    }
}
