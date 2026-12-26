using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ForeverNote.Web.Common.TagHelpers
{

    [HtmlTargetElement("fn-select", Attributes = FOR_ATTRIBUTE_NAME)]
    public class ForeverNoteSelectTagHelper : SelectTagHelper
    {
        private const string FOR_ATTRIBUTE_NAME = "asp-for";
        private const string DISPLAY_HINTATTRIBUTE_NAME = "asp-display-hint";

        public ForeverNoteSelectTagHelper(IHtmlGenerator generator) : base(generator)
        {
        }

        [HtmlAttributeName(DISPLAY_HINTATTRIBUTE_NAME)]
        public bool DisplayHint { get; set; } = true;

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            await base.ProcessAsync(context, output);
            output.TagName = "select";
            output.TagMode = TagMode.StartTagAndEndTag;
            var classValue = "form-control k-input ";
            if (context.AllAttributes.TryGetAttribute("class", out var forAttribute))
            {
                classValue += forAttribute.Value.ToString();
            }
            output.Attributes.SetAttribute("class", classValue);
        }
    }
}
