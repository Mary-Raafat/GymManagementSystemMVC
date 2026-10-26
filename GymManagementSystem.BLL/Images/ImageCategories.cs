namespace GymManagementSystem.BLL.Images
{
    /// <summary>
    /// الفولدرات المسموح الحفظ فيها جوّه فولدر التخزين.
    /// أي category مش هنا بيترفض، وده اللي بيقفل ثغرة الـ path traversal.
    /// </summary>
    public static class ImageCategories
    {
        public const string Members = "members";

        private static readonly HashSet<string> _all =
            new(StringComparer.OrdinalIgnoreCase) 
            {
                Members 
            };

        public static IReadOnlyCollection<string> All => _all;

        public static bool IsValid(string? category) =>
            !string.IsNullOrWhiteSpace(category) && _all.Contains(category);
    }
}
