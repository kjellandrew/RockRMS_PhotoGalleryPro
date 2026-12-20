using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.UI;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Rock;
using Rock.Attribute;
using Rock.Field;
using Rock.Reporting;
using Rock.Utility;
using Rock.Web.UI.Controls;

namespace dev.uplands.PhotoGalleryPro.Field
{
    /// <summary>
    /// "Photo Gallery Pro Photo": an attribute that holds one gallery photo. The stored value is
    /// the photo's Guid (the original in the Photo Gallery Pro File Type), never a copy of the file.
    ///
    /// Lava:
    ///   {{ Item | Attribute:'HeroPhoto' }}            the photo, rendered like {[ photo guid:'…' ]}
    ///   {{ Item | Attribute:'HeroPhoto','Url' }}      URL of the largest web copy (3840 px)
    ///   {{ Item | Attribute:'HeroPhoto','RawValue' }} the Guid, for {[ photo guid:'…' … ]} with sizes or layouts
    /// A photo that pages may not show (deleted, flagged, Public No, older than 3 years) renders
    /// nothing and has no URL.
    ///
    /// Editing: WebForms screens get <see cref="PhotoPicker"/>, which opens the gallery picker
    /// from picker.js. Obsidian screens get the edit component picker.js registers with
    /// Obsidian's field type registry; its edit value is the JSON from <see cref="GetPublicEditValue"/>.
    /// Without picker.js on the page, Obsidian falls back to a text box (paste a Guid).
    /// </summary>
    [RockPlatformSupport( RockPlatform.WebForms, RockPlatform.Obsidian )]
    [Rock.SystemGuid.FieldTypeGuid( SystemGuid.PhotoFieldType )]
    public class PhotoFieldType : FieldType, ILinkableFieldType
    {
        private const int CondensedWidth = 120;

        #region Formatting

        /// <inheritdoc/>
        public override string GetTextValue( string privateValue, Dictionary<string, string> privateConfigurationValues )
        {
            return PhotoInfo.Get( privateValue )?.Title ?? string.Empty;
        }

        /// <inheritdoc/>
        public override string GetHtmlValue( string privateValue, Dictionary<string, string> privateConfigurationValues )
        {
            var photo = PhotoInfo.Get( privateValue );
            if ( photo == null || !photo.IsUsable )
            {
                return string.Empty;
            }

            // Same markup, sizes and rules as the photo shortcode
            return $"{{[ photo guid:'{photo.Guid:D}' ]}}".ResolveMergeFields( new Dictionary<string, object>() );
        }

        /// <inheritdoc/>
        public override string GetCondensedHtmlValue( string privateValue, Dictionary<string, string> privateConfigurationValues )
        {
            return ThumbnailHtml( PhotoInfo.Get( privateValue ) );
        }

        /// <inheritdoc/>
        public override string FormatValue( Control parentControl, string value, Dictionary<string, ConfigurationValue> configurationValues, bool condensed )
        {
            var privateValues = configurationValues?.ToDictionary( cv => cv.Key, cv => cv.Value.Value ) ?? new Dictionary<string, string>();
            return condensed
                ? GetCondensedHtmlValue( value, privateValues )
                : GetHtmlValue( value, privateValues );
        }

        /// <summary>For Lava's 'Url' qualifier: the largest web copy, or empty when pages may not show the photo.</summary>
        public string UrlLink( string value, Dictionary<string, ConfigurationValue> configurationValues )
        {
            var photo = PhotoInfo.Get( value );
            return photo != null && photo.IsUsable ? photo.ImageUrl() : string.Empty;
        }

        /// <summary>
        /// Persisted values are a thumbnail, not the shortcode output: they are saved with the
        /// attribute value and would not notice the photo being flagged or expiring later.
        /// </summary>
        public override PersistedValues GetPersistedValues( string privateValue, Dictionary<string, string> privateConfigurationValues, IDictionary<string, object> cache )
        {
            var photo = PhotoInfo.Get( privateValue );
            var text = photo?.Title ?? string.Empty;
            var html = ThumbnailHtml( photo );
            return new PersistedValues
            {
                TextValue = text,
                CondensedTextValue = text.Truncate( CondensedTruncateLength ),
                HtmlValue = html,
                CondensedHtmlValue = html
            };
        }

        private static string ThumbnailHtml( PhotoInfo photo )
        {
            if ( photo == null || !photo.ThumbGuid.HasValue )
            {
                return string.Empty;
            }

            return $"<img src=\"{HttpUtility.HtmlAttributeEncode( photo.ThumbUrl( CondensedWidth * 2 ) )}\" alt=\"{HttpUtility.HtmlAttributeEncode( photo.Title )}\" style=\"width: {CondensedWidth}px; height: auto;\">";
        }

        #endregion

        #region Obsidian

        /// <summary>
        /// For Obsidian's view mode (picker.js shows the thumbnail and name): the same JSON as
        /// <see cref="GetPublicEditValue"/>. Rock's default would send the bare Guid.
        /// </summary>
        public override string GetPublicValue( string privateValue, Dictionary<string, string> privateConfigurationValues )
        {
            return GetPublicEditValue( privateValue, privateConfigurationValues );
        }

        /// <summary>
        /// For Obsidian's edit component: {"value","text","thumbUrl","problem"} so it can show the
        /// photo without another request; empty when there's no photo.
        /// </summary>
        public override string GetPublicEditValue( string privateValue, Dictionary<string, string> privateConfigurationValues )
        {
            var photo = PhotoInfo.Get( privateValue );
            if ( photo == null )
            {
                return string.Empty;
            }

            return JsonConvert.SerializeObject( new
            {
                value = photo.Guid.ToString( "D" ),
                text = photo.Title,
                thumbUrl = photo.ThumbUrl( 320 ),
                problem = photo.Problem ?? string.Empty
            } );
        }

        /// <summary>Takes that JSON (or a bare Guid); only a Guid of a photo in the gallery is saved.</summary>
        public override string GetPrivateEditValue( string publicValue, Dictionary<string, string> privateConfigurationValues )
        {
            var value = publicValue?.Trim() ?? string.Empty;
            if ( value.StartsWith( "{" ) )
            {
                try
                {
                    value = JObject.Parse( value ).Value<string>( "value" ) ?? string.Empty;
                }
                catch ( JsonException )
                {
                    value = string.Empty;
                }
            }

            var photo = PhotoInfo.Get( value );
            return photo != null ? photo.Guid.ToString( "D" ) : string.Empty;
        }

        #endregion

        #region Edit Control

        /// <inheritdoc/>
        public override Control EditControl( Dictionary<string, ConfigurationValue> configurationValues, string id )
        {
            return new PhotoPicker { ID = id };
        }

        /// <summary>Only a Guid of a photo in the gallery is saved; anything else saves as blank.</summary>
        public override string GetEditValue( Control control, Dictionary<string, ConfigurationValue> configurationValues )
        {
            var picker = control as PhotoPicker;
            if ( picker == null )
            {
                return null;
            }

            var photo = PhotoInfo.Get( picker.PhotoGuid );
            return photo != null ? photo.Guid.ToString( "D" ) : string.Empty;
        }

        /// <inheritdoc/>
        public override void SetEditValue( Control control, Dictionary<string, ConfigurationValue> configurationValues, string value )
        {
            var picker = control as PhotoPicker;
            if ( picker != null )
            {
                picker.PhotoGuid = PhotoInfo.ParseGuid( value )?.ToString( "D" ) ?? string.Empty;
            }
        }

        #endregion

        #region Filter

        /// <summary>No filter control: a photo Guid isn't something people type into a report filter.</summary>
        public override bool HasFilterControl()
        {
            return false;
        }

        #endregion
    }
}
