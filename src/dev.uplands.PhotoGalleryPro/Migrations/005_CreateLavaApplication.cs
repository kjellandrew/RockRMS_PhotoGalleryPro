using System;
using Rock.Plugin;

namespace dev.uplands.PhotoGalleryPro.Migrations
{
    /// <summary>
    /// Creates the Lava Application "PhotoGalleryPro" (slug photo-gallery-pro), its six endpoints
    /// and its security. Each endpoint's template is a single include of a file under
    /// ~/Plugins/dev_uplands/PhotoGalleryPro/, so the Lava is deployed with the plugin and not
    /// stored in the database. Never touches the v1 app (slug photogallery).
    /// Rock's own save hook adds the default auth only when an app is saved through EF,
    /// so the auth rows are inserted here.
    /// </summary>
    [MigrationNumber( 5, "1.16.0" )]
    public class CreateLavaApplication : Migration
    {
        private const string Slug = "photo-gallery-pro";
        private const string IncludeFolder = "~/Plugins/dev_uplands/PhotoGalleryPro/";
        private const string EditorsRoleName = "RSR - Website Editors";
        private const string RockAdminRoleName = "RSR - Rock Administration";

        // LavaEndpointHttpMethod
        private const int Get = 0;
        private const int Post = 1;

        // LavaEndpointSecurityMode
        private const int ApplicationView = 1;
        private const int ApplicationEdit = 2;

        public override void Up()
        {
            AddApplication();

            AddEndpoint( SystemGuid.BrowseEndpoint, "browse", "Gallery cards, filmstrip and picker items, with search, filters and paging.", Get, ApplicationView, "Sql,RockEntity" );
            AddEndpoint( SystemGuid.DetailEndpoint, "detail", "Details panel: preview, metadata, edit form.", Get, ApplicationView, "Sql,RockEntity" );
            AddEndpoint( SystemGuid.UpdateEndpoint, "update", "Saves description, keywords, audience and public.", Post, ApplicationEdit, "Sql,RockEntityModify" );
            AddEndpoint( SystemGuid.RateEndpoint, "rate", "Saves the rating only.", Post, ApplicationEdit, "Sql,RockEntityModify" );
            AddEndpoint( SystemGuid.DeleteEndpoint, "delete", "Soft delete (IsTemporary = 1).", Post, ApplicationEdit, "Sql,RockEntityModify" );
            AddEndpoint( SystemGuid.RestoreEndpoint, "restore", "Recovers a soft-deleted photo.", Post, ApplicationEdit, "Sql,RockEntityModify" );

            var admins = $"(SELECT [Id] FROM [Group] WHERE [Guid] = '{Rock.SystemGuid.Group.GROUP_ADMINISTRATORS}')";
            AddAuth( "ExecuteView", 0, RoleByName( EditorsRoleName ), SystemGuid.AppExecuteViewEditorsAuth );
            AddAuth( "ExecuteView", 1, RoleByName( RockAdminRoleName ), SystemGuid.AppExecuteViewRockAdminAuth );
            AddAuth( "ExecuteView", 2, admins, SystemGuid.AppExecuteViewAdminsAuth );
            AddAuth( "ExecuteEdit", 0, RoleByName( EditorsRoleName ), SystemGuid.AppExecuteEditEditorsAuth );
            AddAuth( "ExecuteEdit", 1, RoleByName( RockAdminRoleName ), SystemGuid.AppExecuteEditRockAdminAuth );
            AddAuth( "ExecuteEdit", 2, admins, SystemGuid.AppExecuteEditAdminsAuth );
            AddAuth( "View", 0, admins, SystemGuid.AppViewAdminsAuth );
            AddAuth( "Edit", 0, admins, SystemGuid.AppEditAdminsAuth );
            AddAuth( "Administrate", 0, admins, SystemGuid.AppAdministrateAdminsAuth );
        }

        public override void Down()
        {
            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL
BEGIN
    DELETE [Auth]
    WHERE [EntityTypeId] = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.LavaApplication')
      AND [EntityId] = @AppId;
    DELETE [LavaEndpoint] WHERE [LavaApplicationId] = @AppId;
    DELETE [LavaApplication] WHERE [Id] = @AppId;
END" );
        }

        private void AddApplication()
        {
            // Rigging carries the Ids the endpoints need, looked up here so they are right on
            // every install. Content blocks don't get rigging, so content.lava uses the GUID.
            Sql( $@"
IF NOT EXISTS (SELECT 1 FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}')
BEGIN
    IF EXISTS (SELECT 1 FROM [LavaApplication] WHERE [Slug] = '{Slug}')
        THROW 50001, 'Photo Gallery Pro: another Lava Application already uses the slug {Slug}.', 1;

    DECLARE @ProTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = '{SystemGuid.ProFileType}');
    DECLARE @ResizedTypeId int = (SELECT [Id] FROM [BinaryFileType] WHERE [Guid] = '{SystemGuid.ResizedFileType}');
    DECLARE @KeywordsTypeId int = (SELECT [Id] FROM [DefinedType] WHERE [Guid] = '{SystemGuid.KeywordsDefinedType}');
    DECLARE @AudienceTypeId int = (SELECT [Id] FROM [DefinedType] WHERE [Guid] = '{Rock.SystemGuid.DefinedType.CONTENT_CHANNEL_AUDIENCE_TYPE}');

    IF @ProTypeId IS NULL OR @ResizedTypeId IS NULL OR @KeywordsTypeId IS NULL OR @AudienceTypeId IS NULL
        THROW 50002, 'Photo Gallery Pro: a File Type or Defined Type is missing. Migrations 1-3 must run first.', 1;

    DECLARE @Rigging nvarchar(max) = CONCAT(
        '{{""FileTypeGuid"":""{SystemGuid.ProFileType}""',
        ',""FileTypeId"":', @ProTypeId,
        ',""ResizedFileTypeId"":', @ResizedTypeId,
        ',""KeywordsDefinedTypeId"":', @KeywordsTypeId,
        ',""AudienceDefinedTypeId"":', @AudienceTypeId,
        ',""PageSize"":48,""StripWidth"":160,""PreviewWidth"":1600,""DetailWidth"":720}}' );

    INSERT INTO [LavaApplication] ([Name], [Description], [IsSystem], [IsActive], [Slug], [AdditionalSettingsJson], [ConfigurationRiggingJson], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'PhotoGalleryPro', N'Photo Gallery Pro: originals with pre-made thumbnail and mid-res files. Created by the dev.uplands.PhotoGalleryPro plugin.', 0, 1, '{Slug}', NULL, @Rigging, GETDATE(), GETDATE(), '{SystemGuid.LavaApplication}');
END" );
        }

        private void AddEndpoint( string guid, string slug, string description, int httpMethod, int securityMode, string commands )
        {
            var template = $"{{% include '{IncludeFolder}{slug}.lava' %}}";

            Sql( $@"
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
IF @AppId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [LavaEndpoint] WHERE [Guid] = '{guid}')
BEGIN
    INSERT INTO [LavaEndpoint] ([Name], [Description], [LavaApplicationId], [Slug], [SecurityMode], [IsSystem], [IsActive], [AdditionalSettingsJson], [HttpMethod], [CodeTemplate], [EnabledLavaCommands], [CreatedDateTime], [ModifiedDateTime], [Guid])
    VALUES (N'{slug}', N'{description.Replace( "'", "''" )}', @AppId, '{slug}', {securityMode}, 0, 1, N'{{""EnableCrossSiteForgeryProtection"":true}}', {httpMethod}, N'{template.Replace( "'", "''" )}', '{commands}', GETDATE(), GETDATE(), '{guid}');
END" );
        }

        private static string RoleByName( string roleName )
        {
            return $"(SELECT TOP 1 [Id] FROM [Group] WHERE [Name] = '{roleName}' AND [IsActive] = 1 ORDER BY [IsSecurityRole] DESC, [Id])";
        }

        /// <summary>
        /// Adds an Allow row for a group on the app. Skipped when the group doesn't exist
        /// (the RSR roles are VRL's; other installs grant access in Rock) or already has that
        /// action on the app (Rock Administrators can be the same group as a named role).
        /// </summary>
        private void AddAuth( string action, int order, string groupIdSql, string authGuid )
        {
            Sql( $@"
DECLARE @EntityTypeId int = (SELECT [Id] FROM [EntityType] WHERE [Name] = 'Rock.Model.LavaApplication');
DECLARE @AppId int = (SELECT [Id] FROM [LavaApplication] WHERE [Guid] = '{SystemGuid.LavaApplication}');
DECLARE @GroupId int = {groupIdSql};
IF @EntityTypeId IS NOT NULL AND @AppId IS NOT NULL AND @GroupId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [Auth] WHERE [Guid] = '{authGuid}')
   AND NOT EXISTS (SELECT 1 FROM [Auth] WHERE [EntityTypeId] = @EntityTypeId AND [EntityId] = @AppId AND [Action] = '{action}' AND [GroupId] = @GroupId)
BEGIN
    INSERT INTO [Auth] ([EntityTypeId], [EntityId], [Order], [Action], [AllowOrDeny], [SpecialRole], [GroupId], [Guid])
    VALUES (@EntityTypeId, @AppId, {order}, '{action}', 'A', 0, @GroupId, '{authGuid}');
END" );
        }
    }
}
