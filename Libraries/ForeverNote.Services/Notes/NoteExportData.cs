using ForeverNote.Core.Domain.Notebooks;
using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The file in an export that the app can load back in
    /// </summary>
    public class NoteExportData
    {
        public const string FILE_NAME = "notes.json";
        public const string FORMAT = "ForeverNote";
        /// <summary>Raise this when older versions of the app can't read the file anymore</summary>
        public const int VERSION = 1;

        public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            // It is a file, not part of a web page
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public string Format { get; set; }
        public int Version { get; set; }
        public DateTime ExportedOnUtc { get; set; }
        public List<NotebookData> Notebooks { get; set; } = new();
        public List<NoteData> Notes { get; set; } = new();
        // Exports from before there were projects don't have what is below
        public List<ProjectData> Projects { get; set; } = new();
        public List<TaskData> Tasks { get; set; } = new();
        public List<HatData> Hats { get; set; } = new();
        /// <summary>Null when there is none</summary>
        public BingoData Bingo { get; set; }
        public SettingsData Settings { get; set; }

        public class NotebookData
        {
            public string Id { get; set; }
            public string ParentId { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public bool IsInbox { get; set; }
            /// <summary>The path of the picture in the ZIP file, or null</summary>
            public string Picture { get; set; }
            /// <summary>Only in older exports, where 0 was none</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public int DisplayOrder { get; set; }
            /// <summary>Null in older exports</summary>
            public int? SortOrder { get; set; }

            public int GetSortOrder() => SortOrder ?? (IsInbox ? Notebook.INBOX_DISPLAY_ORDER : DisplayOrder == 0 ? Notebook.DEFAULT_DISPLAY_ORDER : DisplayOrder);
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
        }

        public class NoteData
        {
            public string Id { get; set; }
            public string NotebookId { get; set; }
            public string Title { get; set; }
            public string Body { get; set; }
            public bool BodyIsHtml { get; set; }
            public List<string> Tags { get; set; } = new();
            public bool IsPinned { get; set; }
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
            public DateTime LastViewedOnUtc { get; set; }
            public List<ImageData> Images { get; set; } = new();
            public List<RecordingData> Recordings { get; set; } = new();
            public List<FileData> Files { get; set; } = new();
            public List<AlertData> Alerts { get; set; } = new();
        }

        public class AlertData
        {
            public string Message { get; set; }
            /// <summary>The name of a NoteAlertDelivery</summary>
            public string Delivery { get; set; }
            public DateTime StartOnUtc { get; set; }
            public string TimeZoneId { get; set; }
            public string Repeat { get; set; }
            /// <summary>Null when it doesn't go off anymore</summary>
            public DateTime? NextOnUtc { get; set; }
            public DateTime? RangOnUtc { get; set; }
        }

        // The priorities, efforts and so on are names, so the file can be read without the app
        public class ProjectData
        {
            public string Id { get; set; }
            /// <summary>Empty at the top level</summary>
            public string ParentId { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public string Status { get; set; }
            public bool IsOngoing { get; set; }
            public string Priority { get; set; }
            public bool IsReward { get; set; }
            public string NotebookId { get; set; }
            public List<string> Tags { get; set; } = new();
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
        }

        public class TaskData
        {
            public string Id { get; set; }
            /// <summary>Empty when it isn't in a project</summary>
            public string ProjectId { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public string Effort { get; set; }
            public string Priority { get; set; }
            public bool IsToDo { get; set; }
            public DateTime? StartedOnUtc { get; set; }
            public bool IsWaitingOn { get; set; }
            public string WaitingFor { get; set; }
            public DateTime? WaitingSinceUtc { get; set; }
            public bool IsReward { get; set; }
            public DateOnly? DueOn { get; set; }
            public List<string> NoteIds { get; set; } = new();
            public List<string> Tags { get; set; } = new();
            public DateTime? CompletedOnUtc { get; set; }
            public string Repeat { get; set; }
            public int DailyOrder { get; set; }
            public DateTime? ReadyOnUtc { get; set; }
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
            /// <summary>The times that a repeating task was done</summary>
            public List<CompletionData> Completions { get; set; } = new();
        }

        public class CompletionData
        {
            public DateTime DoneOnUtc { get; set; }
            public DateOnly? DueOn { get; set; }
            public string Repeat { get; set; }
        }

        public class HatData
        {
            public string Id { get; set; }
            public string Name { get; set; }
            /// <summary>An empty one stands for the tasks without a project</summary>
            public List<string> ProjectIds { get; set; } = new();
            public List<string> Priorities { get; set; } = new();
            public List<string> Efforts { get; set; } = new();
            public bool? IsToDo { get; set; }
            public bool? IsReward { get; set; }
            public bool? IsRepeating { get; set; }
        }

        public class BingoData
        {
            public int Size { get; set; }
            /// <summary>Row by row. An empty one is a free square.</summary>
            public List<string> TaskIds { get; set; } = new();
            public string HatId { get; set; }
            public string RewardId { get; set; }
            public DateTime? RewardTakenOnUtc { get; set; }
            /// <summary>What was done before doesn't count</summary>
            public DateTime CreatedOnUtc { get; set; }
        }

        /// <summary>
        /// What someone chose. Not what belongs to one computer, like folders, and no passwords or email account.
        /// </summary>
        public class SettingsData
        {
            public string AppName { get; set; }
            public bool ShowNotesOfNotebooksInside { get; set; }
            public int MaxImageMegabytes { get; set; }
            public int ImageHeight { get; set; }
            public string NoteOrder { get; set; }
            public string ScratchpadNoteId { get; set; }
            public DateTime? LastReviewOnUtc { get; set; }
            /// <summary>Null when rewards aren't earned</summary>
            public RewardsData Rewards { get; set; }
        }

        public class RewardsData
        {
            /// <summary>How many tasks have to be done for a reward</summary>
            public int Every { get; set; }
            /// <summary>Tasks that were done toward the next one</summary>
            public int Progress { get; set; }
            public int Available { get; set; }
        }

        public class ImageData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
        }

        public class FileData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Name { get; set; }
            public DateTime CreatedOnUtc { get; set; }
        }

        public class RecordingData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Title { get; set; }
            public int DurationSeconds { get; set; }
            public DateTime CreatedOnUtc { get; set; }
        }
    }
}
