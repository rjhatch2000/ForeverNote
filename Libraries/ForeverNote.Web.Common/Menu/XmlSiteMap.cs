using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Extensions;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Services.Media;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace ForeverNote.Web.Common.Menu
{
    /// <summary>
    /// XML sitemap
    /// </summary>
    public partial class XmlSiteMap : IXmlSiteMap
    {
        #region Fields

        private readonly IMediaFileStore _fileStore;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;
        private readonly ITrashService _trashService;
        private readonly NoteAppSettings _noteAppSettings;
        private readonly ProjectService _projectService;
        private readonly CurrentAccount _currentAccount;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        public XmlSiteMap(
            IMediaFileStore fileStore,
            INotebookService notebookService,
            INoteService noteService,
            ITrashService trashService,
            NoteAppSettings noteAppSettings,
            ProjectService projectService,
            CurrentAccount currentAccount
        )
        {
            RootNode = new SiteMapNode();
            _fileStore = fileStore;
            _notebookService = notebookService;
            _noteService = noteService;
            _trashService = trashService;
            _noteAppSettings = noteAppSettings;
            _projectService = projectService;
            _currentAccount = currentAccount;
        }

        #endregion

        #region Utilities

        /// <returns>A task that represents the asynchronous operation</returns>
        protected virtual async Task IterateAsync(SiteMapNode siteMapNode, XmlNode xmlNode)
        {
            await PopulateNodeAsync(siteMapNode, xmlNode);

            foreach (XmlNode xmlChildNode in xmlNode.ChildNodes)
                if (xmlChildNode.LocalName.Equals("siteMapNode", StringComparison.InvariantCultureIgnoreCase))
                {
                    var siteMapChildNode = new SiteMapNode();
                    siteMapNode.ChildNodes.Add(siteMapChildNode);

                    await IterateAsync(siteMapChildNode, xmlChildNode);
                }
        }

        /// <returns>A task that represents the asynchronous operation</returns>
        protected virtual async Task PopulateNodeAsync(SiteMapNode siteMapNode, XmlNode xmlNode)
        {
            //system name
            siteMapNode.SystemName = GetStringValueFromAttribute(xmlNode, "SystemName");

            //title
            ////var nopResource = GetStringValueFromAttribute(xmlNode, "nopResource");
            ////siteMapNode.Title = await _localizationService.GetResourceAsync(nopResource);
            siteMapNode.Title = GetStringValueFromAttribute(xmlNode, "Title") ?? "";

            //routes, url
            var controllerName = GetStringValueFromAttribute(xmlNode, "controller");
            var actionName = GetStringValueFromAttribute(xmlNode, "action");
            var url = GetStringValueFromAttribute(xmlNode, "url");
            if (!string.IsNullOrEmpty(controllerName) && !string.IsNullOrEmpty(actionName))
            {
                siteMapNode.ControllerName = controllerName;
                siteMapNode.ActionName = actionName;
            }
            else if (!string.IsNullOrEmpty(url))
                siteMapNode.Url = url;

            //image URL
            siteMapNode.IconClass = GetStringValueFromAttribute(xmlNode, "IconClass");

            //////permission name
            ////var permissionNames = GetStringValueFromAttribute(xmlNode, "PermissionNames");
            ////if (!string.IsNullOrEmpty(permissionNames))
            ////    siteMapNode.Visible = await permissionNames.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
            ////        .AnyAwaitAsync(async permissionName => await _permissionService.AuthorizeAsync(permissionName.Trim()));
            ////else
            siteMapNode.Visible = true;

            // Open URL in new tab
            var openUrlInNewTabValue = GetStringValueFromAttribute(xmlNode, "OpenUrlInNewTab");
            if (!string.IsNullOrWhiteSpace(openUrlInNewTabValue) && bool.TryParse(openUrlInNewTabValue, out var booleanResult))
                siteMapNode.OpenUrlInNewTab = booleanResult;
        }

        private static string? GetStringValueFromAttribute(XmlNode node, string attributeName)
        {
            string? value = null;

            if (node.Attributes != null && node.Attributes.Count > 0)
            {
                var attribute = node.Attributes[attributeName];

                if (attribute != null)
                    value = attribute.Value;
            }

            return value;
        }

        #endregion

        #region Methods

        /// <summary>
        /// Load sitemap
        /// </summary>
        /// <param name="physicalPath">Filepath to load a sitemap</param>
        /// <returns>A task that represents the asynchronous operation</returns>
        public virtual async Task LoadFromAsync(string physicalPath)
        {
            ////var filePath = _fileProvider.MapPath(physicalPath);
            var filePath = CommonPath.WebMapPath(physicalPath);

            ////var content = await _fileProvider.ReadAllTextAsync(filePath, Encoding.UTF8);
            var content = await _fileStore.ReadAllText(filePath);

            if (!string.IsNullOrEmpty(content))
            {
                var doc = new XmlDocument();
                using (var sr = new StringReader(content))
                {
                    using var xr = XmlReader.Create(sr,
                        new XmlReaderSettings
                        {
                            CloseInput = true,
                            IgnoreWhitespace = true,
                            IgnoreComments = true,
                            IgnoreProcessingInstructions = true
                        });

                    doc.Load(xr);
                }
                if (doc.DocumentElement?.FirstChild is { } xmlRootNode)
                {
                    await IterateAsync(RootNode, xmlRootNode);
                }

                await PopulateNavigationAsync();
            }
        }

        //TODO: This has some very specific implementations for the website, and probably should not be part of this project
        public async Task PopulateNavigationAsync()
        {
            // Get the root counts...
            var pinnedNode = RootNode.ChildNodes.First(x => x.SystemName == "Pinned");
            pinnedNode.Title = string.Format(pinnedNode.Title, await _noteService.GetPinnedNoteCountAsync());

            var notesNode = RootNode.ChildNodes.First(x => x.SystemName == "Notes");
            notesNode.Title = string.Format(notesNode.Title, await _noteService.GetNoteCountAsync());

            var projectsNode = RootNode.ChildNodes.First(x => x.SystemName == "Projects");
            var projects = await _projectService.GetProjects();
            // The others are only on the page with all projects
            var activeProjects = projects.Where(x => x.IsActive).ToLookup(x => x.Parent?.Id ?? "");
            var openCounts = await _projectService.GetOpenCounts(projects);
            projectsNode.Title = string.Format(projectsNode.Title, activeProjects.Sum(x => x.Count()));
            projectsNode.ChildNodes = prepareProjectNodes("");

            IList<SiteMapNode> prepareProjectNodes(string parentId) => activeProjects[parentId].Select(x => new SiteMapNode()
            {
                SystemName = $"project-{x.Id}",
                Url = $"/projects/{x.Id}",
                Title = x.Name,
                Count = openCounts[x.Id],
                IconClass = "fas fa-tasks",
                Visible = true,
                Expanded = x.NavigationExpanded,
                ChildNodes = prepareProjectNodes(x.Id),
            }).ToList();

            var tasksNode = RootNode.ChildNodes.First(x => x.SystemName == "Tasks");
            tasksNode.Title = string.Format(tasksNode.Title, await _noteService.GetOpenTaskCountAsync());

            var trashNode = RootNode.ChildNodes.First(x => x.SystemName == "Trash");
            trashNode.Title = string.Format(trashNode.Title, await _trashService.GetNoteCount() + await _projectService.GetDeletedCount());

            RootNode.ChildNodes.First(x => x.SystemName == "ScheduleTasks").Visible = await _currentAccount.Can(Permission.ManageScheduledTasks);
            RootNode.ChildNodes.First(x => x.SystemName == "Reports").Visible = await _currentAccount.Can(Permission.ViewReports);

            // Get the notebooks...
            var notebooksNode = RootNode.ChildNodes.First(x => x.SystemName == "Notebooks");
            var notebooks = await _notebookService.GetAllNotebooks();

            IList<SiteMapNode> prepareChildNodes(Notebook notebook)
            {
                var childNotebooks =
                    notebooks
                        .Where(x => x.ParentNotebookId == notebook.Id)
                        .ToList();

                if (!childNotebooks.Any())
                    return new List<SiteMapNode>();

                return childNotebooks.Select(x => new SiteMapNode()
                {
                    SystemName = $"notebook-{x.Id}",
                    Url = $"/Notebooks/Notebook/{x.Id}",
                    Title = $"{x.Name} ({_noteService.GetNotebookNoteCount(x.Id, _noteAppSettings.ShowNotesOfNotebooksInside)})",
                    PictureUrl = x.GetPictureUrl(),
                    IconClass = x.IsInbox ? "fas fa-inbox" : "fas fa-book",
                    Visible = true,
                    Expanded = x.NavigationExpanded,
                    ChildNodes = prepareChildNodes(x),
                }).ToList();
            }

            var rootNotebooks = notebooks.Where(x => string.IsNullOrEmpty(x.ParentNotebookId)).ToList();
            foreach (var notebook in rootNotebooks)
            {
                var notebookNode = new SiteMapNode()
                {
                    SystemName = $"notebook-{notebook.Id}",
                    Url = $"/Notebooks/Notebook/{notebook.Id}",
                    Title = $"{notebook.Name} ({_noteService.GetNotebookNoteCount(notebook.Id, _noteAppSettings.ShowNotesOfNotebooksInside)})",
                    PictureUrl = notebook.GetPictureUrl(),
                    IconClass = notebook.IsInbox ? "fas fa-inbox" : "fas fa-book",
                    Visible = true,
                    Expanded = notebook.NavigationExpanded,
                    ChildNodes = prepareChildNodes(notebook),
                };

                notebooksNode.ChildNodes.Add(notebookNode);
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// Root node
        /// </summary>
        public SiteMapNode RootNode { get; set; }

        #endregion
    }
}
