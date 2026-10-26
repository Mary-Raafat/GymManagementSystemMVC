namespace GymManagementSystem.BLL.Images
{
    /// <summary>
    /// صورة مقروءة من التخزين مع الـ content type بتاعها.
    /// الـ caller مسؤول عن عمل Dispose للـ <see cref="Content"/>.
    /// </summary>
    public sealed record ImageFile(Stream Content, string ContentType);
}
