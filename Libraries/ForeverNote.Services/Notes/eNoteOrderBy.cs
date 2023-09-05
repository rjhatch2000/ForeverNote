namespace ForeverNote.Services.Notes
{
    // If any additions are made here, don't forget to make an update in the ForeverNote.Services.Notes.NoteExtensions.Sort method
    public enum eNoteOrderBy
    {
        CreatedDateAscending,
        CreatedDateDescending,
        DisplayOrderAscending,
        DisplayOrderDescending,
        LastViewedOnAscending,
        LastViewedOnDescending,
        TitleAscending,
        TitleDescending,
        UpdatedDateAscending,
        UpdatedDateDescending,

    }
}
