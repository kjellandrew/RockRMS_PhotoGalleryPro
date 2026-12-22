using System;

using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Photographer: a Person attribute on the Photo Gallery Pro File Type. Which people can be
    /// chosen comes from a group picked on the setup page (Rock system setting
    /// dev_uplands.PhotoGalleryPro.PhotographersGroup); until one is picked the field is hidden.
    /// </summary>
    [MigrationNumber( 24, "1.16.0" )]
    public class AddPhotographer : Migration
    {
        public override void Up()
        {
            var id = SqlScalar( $"SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = '{SystemGuid.ProFileType}'" );
            if ( id == null || id == DBNull.Value )
            {
                throw new InvalidOperationException( $"Photo Gallery Pro: File Type {SystemGuid.ProFileType} was not found. Migration 2 must run first." );
            }

            RockMigrationHelper.AddOrUpdateEntityAttributeByGuid(
                "Rock.Model.BinaryFile",
                Rock.SystemGuid.FieldType.PERSON,
                "BinaryFileTypeId",
                Convert.ToInt32( id ).ToString(),
                "Photographer",
                string.Empty,
                "Who took the photo: a member of the Photographers group chosen on the Photo Gallery Pro setup page.",
                13,
                string.Empty,
                SystemGuid.PhotographerAttribute,
                AttributeKey.Photographer );
        }

        public override void Down()
        {
            RockMigrationHelper.DeleteAttribute( SystemGuid.PhotographerAttribute );
        }
    }
}
