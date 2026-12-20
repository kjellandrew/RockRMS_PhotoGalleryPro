using System.Web.UI;
using System.Web.UI.WebControls;

using Rock.Web.UI;
using Rock.Web.UI.Controls;

namespace dev.uplands.PhotoGalleryPro.Field
{
    /// <summary>
    /// WebForms edit control for the Photo attribute: a thumbnail of the chosen photo with
    /// Choose from gallery / Change / Remove. The buttons are handled by picker.js (a click
    /// handler on the document, so controls added by an UpdatePanel work too), which opens the
    /// gallery picker in "choose" mode and writes the photo's Guid into the hidden field.
    /// </summary>
    public class PhotoPicker : CompositeControl, IRockControl
    {
        /// <summary>picker.js, also loaded on every internal page by the loader block (migrations 15, 22 and 23).</summary>
        public const string ScriptPath = "~/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=3";

        private readonly HiddenField _hfGuid = new HiddenField();

        public PhotoPicker()
        {
            RequiredFieldValidator = new HiddenFieldValidator();
            HelpBlock = new HelpBlock();
            WarningBlock = new WarningBlock();
        }

        /// <summary>The chosen photo's Guid, or empty.</summary>
        public string PhotoGuid
        {
            get { EnsureChildControls(); return ( _hfGuid.Value ?? string.Empty ).Trim(); }
            set { EnsureChildControls(); _hfGuid.Value = value ?? string.Empty; }
        }

        #region IRockControl

        public string Label
        {
            get { return ViewState["Label"] as string ?? string.Empty; }
            set { ViewState["Label"] = value; }
        }

        public string FormGroupCssClass
        {
            get { return ViewState["FormGroupCssClass"] as string ?? string.Empty; }
            set { ViewState["FormGroupCssClass"] = value; }
        }

        public string Help
        {
            get { return HelpBlock != null ? HelpBlock.Text : string.Empty; }
            set { if ( HelpBlock != null ) { HelpBlock.Text = value; } }
        }

        public string Warning
        {
            get { return WarningBlock != null ? WarningBlock.Text : string.Empty; }
            set { if ( WarningBlock != null ) { WarningBlock.Text = value; } }
        }

        public bool Required
        {
            get { return ViewState["Required"] as bool? ?? false; }
            set { ViewState["Required"] = value; }
        }

        public string RequiredErrorMessage
        {
            get { return RequiredFieldValidator != null ? RequiredFieldValidator.ErrorMessage : string.Empty; }
            set { if ( RequiredFieldValidator != null ) { RequiredFieldValidator.ErrorMessage = value; } }
        }

        public string ValidationGroup
        {
            get { return RequiredFieldValidator.ValidationGroup; }
            set { RequiredFieldValidator.ValidationGroup = value; }
        }

        public virtual bool IsValid => !Required || RequiredFieldValidator == null || RequiredFieldValidator.IsValid;

        public HelpBlock HelpBlock { get; set; }

        public WarningBlock WarningBlock { get; set; }

        public RequiredFieldValidator RequiredFieldValidator { get; set; }

        #endregion

        protected override void CreateChildControls()
        {
            base.CreateChildControls();
            Controls.Clear();

            _hfGuid.ID = ID + "_hfGuid";
            Controls.Add( _hfGuid );

            RequiredFieldValidator.InitialValue = string.Empty;
            RequiredFieldValidator.ControlToValidate = _hfGuid.ID;
            RequiredFieldValidator.Display = ValidatorDisplay.Dynamic;
            RequiredFieldValidator.CssClass = "validation-error help-inline";
            RequiredFieldValidator.Enabled = Required;
            Controls.Add( RequiredFieldValidator );

            HelpBlock.ID = ID + "_hb";
            Controls.Add( HelpBlock );
            WarningBlock.ID = ID + "_wb";
            Controls.Add( WarningBlock );
        }

        protected override void OnLoad( System.EventArgs e )
        {
            base.OnLoad( e );
            // Pages outside the internal site have no loader block
            if ( Page is RockPage )
            {
                RockPage.AddScriptLink( Page, ScriptPath, false );
            }
        }

        public override void RenderControl( HtmlTextWriter writer )
        {
            if ( Visible )
            {
                // Renders the label, help, warning, this control (RenderBaseControl) and the validator
                RockControlHelper.RenderControl( this, writer );
            }
        }

        public void RenderBaseControl( HtmlTextWriter writer )
        {
            var photo = PhotoInfo.Get( PhotoGuid );
            var hasPhoto = photo != null;
            var hide = " style=\"display: none;\"";

            writer.Write( $"<div id=\"{ClientID}\" class=\"pgp-pf\" data-pgp-pf>" );
            _hfGuid.RenderControl( writer );

            writer.Write( $"<img class=\"pgp-pf-thumb\" data-pgp-pf-part=\"thumb\" alt=\"\" src=\"{Encode( hasPhoto ? photo.ThumbUrl( 320 ) : string.Empty )}\" style=\"display: {( hasPhoto && photo.ThumbGuid.HasValue ? "block" : "none" )}; max-width: 160px; max-height: 120px; margin-bottom: 6px; border-radius: 4px;\">" );
            writer.Write( $"<div class=\"pgp-pf-name\" data-pgp-pf-part=\"name\"{( hasPhoto ? string.Empty : hide )}>{Encode( hasPhoto ? photo.Title : string.Empty )}</div>" );

            var problem = hasPhoto ? photo.Problem : ( PhotoGuid != string.Empty ? "it is no longer in the gallery" : null );
            writer.Write( $"<div class=\"text-warning small\" data-pgp-pf-part=\"problem\"{( problem == null ? hide : string.Empty )}>{( problem == null ? string.Empty : Encode( "Pages won't show this photo: " + problem + "." ) )}</div>" );

            writer.Write( "<div class=\"pgp-pf-actions\" style=\"margin-top: 4px;\">" );
            writer.Write( $"<button type=\"button\" class=\"btn btn-default btn-xs\" data-pgp-pf-act=\"choose\" data-pgp-pf-empty-text=\"Choose from gallery\" data-pgp-pf-set-text=\"Change\"><i class=\"ti ti-photo\"></i> <span>{( PhotoGuid != string.Empty ? "Change" : "Choose from gallery" )}</span></button> " );
            writer.Write( $"<button type=\"button\" class=\"btn btn-link btn-xs\" data-pgp-pf-act=\"remove\"{( PhotoGuid != string.Empty ? string.Empty : hide )}>Remove</button>" );
            writer.Write( "</div></div>" );
        }

        private static string Encode( string value )
        {
            return System.Web.HttpUtility.HtmlAttributeEncode( value ?? string.Empty );
        }
    }
}
