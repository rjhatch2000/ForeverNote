using ForeverNote.Core.Domain.Projects;
using System;
using System.Collections.Generic;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// What an import added, or would add
    /// </summary>
    public class TaskImportResult
    {
        public int ProjectsAdded { get; set; }
        public int TasksAdded { get; set; }
        /// <summary>How many of the added tasks are done, and don't repeat</summary>
        public int DoneTasksAdded { get; set; }
        public int HatsAdded { get; set; }
        /// <summary>The times that repeating and daily tasks were done</summary>
        public int CompletionsAdded { get; set; }
        /// <summary>How many of the added projects and tasks are in the trash</summary>
        public int AddedToTrash { get; set; }
        /// <summary>Projects, tasks and hats that were imported before</summary>
        public int AlreadyHere { get; set; }
        /// <summary>The tasks among them that were changed to what is in the file</summary>
        public IList<ProjectTask> ReplacedTasks { get; } = [];
        /// <summary>What can't be the same here</summary>
        public IList<string> Remarks { get; } = [];
    }

    /// <summary>
    /// The file can't be imported. The message is for the user.
    /// </summary>
    public class TaskImportException(string message) : Exception(message)
    {
    }
}
