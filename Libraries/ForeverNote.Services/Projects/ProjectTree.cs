using ForeverNote.Core.Domain.Projects;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// Projects can be inside other projects
    /// </summary>
    public static class ProjectTree
    {
        /// <summary>
        /// Sets <see cref="Project.Parent"/>
        /// </summary>
        /// <param name="projects">All of them, also those in the trash</param>
        public static void Link(IList<Project> projects)
        {
            var projectsById = projects.ToDictionary(x => x.Id);
            foreach (var project in projects)
                project.Parent = null;
            foreach (var project in projects)
            {
                // One that would be inside itself stays at the top level, or there would be no end to it
                if (projectsById.GetValueOrDefault(project.ParentId ?? "") is { } parent && !parent.GetPath().Contains(project))
                    project.Parent = parent;
            }
        }

        /// <summary>
        /// Every project is followed by the ones inside it
        /// </summary>
        /// <param name="projects">In the order that the ones in the same place should have</param>
        public static IList<Project> Flatten(IEnumerable<Project> projects)
        {
            var list = projects.ToList();
            var projectsByParent = list.ToLookup(x => x.Parent);
            var result = new List<Project>();
            void Add(Project parent)
            {
                foreach (var project in projectsByParent[parent])
                {
                    result.Add(project);
                    Add(project);
                }
            }
            Add(null);
            return result;
        }
    }
}
