using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Field type "Photo Gallery Pro Photo" (Field/PhotoFieldType.cs): an attribute that holds one
    /// gallery photo. Its edit control is driven by picker.js, so the Insert from Gallery loader
    /// block moves to picker.js?v=2 (PhotoPicker.ScriptPath uses the same URL).
    /// </summary>
    [MigrationNumber( 22, "1.16.0" )]
    public class AddPhotoFieldType : Migration
    {
        private const string LoaderHtml = "<script src=\"/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=2\" data-gallery-url=\"/photo-gallery\" defer></script>";
        private const string OldLoaderHtml = "<script src=\"/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=1\" data-gallery-url=\"/photo-gallery\" defer></script>";

        public override void Up()
        {
            RockMigrationHelper.UpdateFieldType(
                "Photo Gallery Pro Photo",
                "One photo from Photo Gallery Pro, chosen in the gallery picker. Stores the photo's Guid.",
                "dev.uplands.PhotoGalleryPro",
                "dev.uplands.PhotoGalleryPro.Field.PhotoFieldType",
                SystemGuid.PhotoFieldType,
                false );

            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.PickerLoaderBlock, LoaderHtml, SystemGuid.PickerLoaderHtmlContent );
        }

        public override void Down()
        {
            RockMigrationHelper.UpdateHtmlContentBlock( SystemGuid.PickerLoaderBlock, OldLoaderHtml, SystemGuid.PickerLoaderHtmlContent );

            // Attributes of this type would block the delete; they keep it until they are removed
            Sql( $@"
DECLARE @FieldTypeId int = (SELECT [Id] FROM [FieldType] WHERE [Guid] = '{SystemGuid.PhotoFieldType}');
IF @FieldTypeId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [Attribute] WHERE [FieldTypeId] = @FieldTypeId)
    DELETE FROM [FieldType] WHERE [Id] = @FieldTypeId;" );
        }
    }
}
