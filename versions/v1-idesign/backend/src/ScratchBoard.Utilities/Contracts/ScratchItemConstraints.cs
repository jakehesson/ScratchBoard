namespace ScratchBoard.Utilities.Contracts;

public static class ScratchItemConstraints
{
    public const int MinTitleLength = 1;
    public const int MaxTitleLength = 120;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCategoryLength = 32;
    public const int MaxTagCount = 10;
    public const int MinTagLength = 1;
    public const int MaxTagLength = 24;
    public const int MaxSearchQueryLength = 100;
    public const int MinVersion = 1;
}
