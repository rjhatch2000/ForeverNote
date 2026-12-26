using ForeverNote.Core;
using ForeverNote.Services.Localization;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ForeverNote.Web.Common.TagHelpers
{
    [HtmlTargetElement("fn-label", Attributes = FOR_ATTRIBUTE_NAME)]
    public class LabelRequiredTagHelper : LabelTagHelper
    {
        private const string FOR_ATTRIBUTE_NAME = "asp-for";
        private const string DISPLAY_HINT_ATTRIBUTE_NAME = "asp-display-hint";
        private const string REQUIRED_ATTRIBUTE_NAME = "asp-required";

        private readonly IWorkContext _workContext;
        private readonly ITranslationService _translationService;

        public LabelRequiredTagHelper(
            IHtmlGenerator generator,
            IWorkContext workContext,
            ITranslationService translationService
        ) : base(generator)
        {
            _workContext = workContext;
            _translationService = translationService;
        }

        [HtmlAttributeName(DISPLAY_HINT_ATTRIBUTE_NAME)]
        public bool DisplayHint { get; set; } = true;

        [HtmlAttributeName(REQUIRED_ATTRIBUTE_NAME)]
        public bool RequiredAttribute { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            await base.ProcessAsync(context, output);
            output.TagName = "label";
            output.TagMode = TagMode.StartTagAndEndTag;
            var classValue = output.Attributes.ContainsName("class")
                                ? $"{output.Attributes["class"].Value}"
                                : "control-label col-md-3 col-sm-3";
            if (RequiredAttribute)
            {
                classValue += " required";
            }
            output.Attributes.SetAttribute("class", classValue);

            var resourceDisplayName = For.Metadata.GetDisplayName();

            var langId = _workContext.WorkingLanguage?.Id;

            var resource = _translationService.GetResource(
                resourceDisplayName.ToLowerInvariant(), langId, returnEmptyIfNotFound: true);

            if (!string.IsNullOrEmpty(resource))
            {
                _ = output.Content.SetContent(resource);
            }

            if (DisplayHint)
            {

                var hintResource = _translationService.GetResource(
                    resourceDisplayName + ".Hint", langId, returnEmptyIfNotFound: true);

                if (!string.IsNullOrEmpty(hintResource))
                {
                    _ = output.Content.AppendHtml($"<p class='hint'>{hintResource}</p>");
                }
            }
        }
    }
}
