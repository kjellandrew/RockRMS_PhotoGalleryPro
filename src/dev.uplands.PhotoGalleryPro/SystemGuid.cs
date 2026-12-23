namespace dev.uplands.PhotoGalleryPro
{
    /// <summary>
    /// Fixed GUIDs for everything this plugin creates or registers.
    /// Never change a GUID once it has shipped.
    /// </summary>
    public static class SystemGuid
    {
        #region File Types

        /// <summary>File Type "Photo Gallery Pro": the full-resolution originals.</summary>
        public const string ProFileType = "83deab58-3e98-430b-ad2a-90b8fbe0c3ff";

        /// <summary>File Type "Photo Gallery Resized": the generated thumbnail and mid-res files.</summary>
        public const string ResizedFileType = "1fb2d8d9-8015-4adc-931b-54c770b70c35";

        #endregion

        #region Defined Types

        /// <summary>Defined Type "Photo Gallery Pro Keywords".</summary>
        public const string KeywordsDefinedType = "2007379f-0ea3-4607-b0b1-2e1ef7153668";

        #endregion

        #region Attributes on Photo Gallery Pro files

        public const string KeywordsAttribute = "7c782469-e9e8-4fb9-898c-53aefdb141bb";
        public const string AudienceAttribute = "f03feefa-1f4e-4d2a-9b6d-3f0e25aa5cde";
        public const string RatingAttribute = "61e567bd-760f-4464-b84d-83d4e3c885c0";
        public const string IsPublicAttribute = "2b975e68-9aa5-46be-a2fe-c43a3cc18c22";
        public const string DateTakenAttribute = "c908006a-f8a5-4a60-b33a-48ee53050ef6";
        public const string ThumbnailAttribute = "03523789-e61d-4a53-92e6-f9d08e8f4c8e";
        public const string MidResAttribute = "e05e356d-f369-4659-8c30-31b6d93a236f";
        public const string StatusAttribute = "ec88cad7-7989-470b-8d79-3e2dce11c728";
        public const string StatusDetailAttribute = "9baf57b5-6680-4c06-b7fd-14f54e98afb7";
        public const string FlagReasonAttribute = "65a136b2-d4f7-4623-aefb-fe2d9ba014bf";
        public const string FlagNoteAttribute = "c140fa70-99de-41ac-b364-677537d51c92";
        public const string FlaggedByAttribute = "2560134b-4c56-4428-9f53-d2554db6b164";
        public const string FlaggedDateTimeAttribute = "122774a7-ea06-4acb-ad9b-a8e1f7f63280";

        /// <summary>Photographer (Person field type): a member of the group chosen on the setup page.</summary>
        public const string PhotographerAttribute = "a51f9718-3aaa-40b7-8827-4996abd11677";

        #endregion

        #region Attributes on Photo Gallery Resized files

        public const string SourceAttribute = "abd7c08f-a5ab-4a2b-8ea3-df7000362ce7";
        public const string RenditionAttribute = "0d447cc3-4de5-4175-8cef-728fd2811455";

        #endregion

        #region Attribute qualifiers

        public const string KeywordsDefinedTypeQualifier = "19dc7ee7-923c-4da8-92a3-1326adab8df5";
        public const string KeywordsAllowMultipleQualifier = "cfd5d1f6-921e-4782-88dd-59e13841c6dc";
        public const string KeywordsAllowAddQualifier = "e1df069f-d10a-4bdc-b7c6-e2209d8825c2";
        public const string AudienceDefinedTypeQualifier = "ff08737f-7bdd-4904-8b05-46b454771d4d";
        public const string AudienceAllowMultipleQualifier = "49da5fb3-4d14-4433-9953-60b28edcdd5e";
        public const string RatingMaxQualifier = "fed3b374-85bd-41df-ae85-52f5d2364c41";
        public const string ThumbnailFileTypeQualifier = "5959a483-5234-4852-9bb6-39e30177bf8a";
        public const string MidResFileTypeQualifier = "890852f2-c197-4bbe-a201-f2f57abb6cca";

        #endregion

        #region Security (Auth rows)

        public const string ProEditEditorsAuth = "706e8559-d3b1-457f-961b-4239dd57c190";
        public const string ProEditAdminsAuth = "f8fa3649-60c2-4338-8f8e-bfc104e871cb";
        public const string ProEditDenyAllAuth = "b795257c-2f16-4afa-b5fc-eb09f23da560";
        public const string ResizedEditAdminsAuth = "59fe94f2-fdfd-40e7-b55c-0be55334527d";
        public const string ResizedEditDenyAllAuth = "8f24181f-efc5-4e4c-8af9-4e1e63bac1c1";

        #endregion

        #region REST

        /// <summary>REST controller registration.</summary>
        public const string RestController = "c1b7ef96-be87-4eb3-a4ff-cb4b2ed34522";

        /// <summary>REST action: GET Status.</summary>
        public const string StatusRestAction = "468b79e0-2b3e-4eb5-9395-0bd69ae72c54";

        /// <summary>REST action: POST Process.</summary>
        public const string ProcessRestAction = "43516ac9-35c1-44cb-b751-deb379d5e827";

        /// <summary>REST actions for the setup page: GET Setup/Info, POST Setup/Storage, POST Setup/Roles.</summary>
        public const string SetupInfoRestAction = "71ecc8a8-bf8d-4833-8e8b-c5c96e817c43";
        public const string SetupStorageRestAction = "bd702141-4123-4d57-9f15-9e76739d41a6";
        public const string SetupRolesRestAction = "c981838e-adc7-437b-a92f-cf980dbe337a";
        public const string SetupGroupsRestAction = "934b6fc8-56ae-4b2e-a1e5-70b638385995";
        public const string SetupPhotographersRestAction = "d2e5b51b-a912-40c3-ab6b-519f4589ff81";
        public const string SetupCleanupRestAction = "e5dfd38e-1d97-407a-ba88-596006a4e9ec";
        public const string SetupDuplicatesRestAction = "5128a29c-4ce9-415c-a370-7b8186a841ea";
        public const string SetupNotDuplicatesRestAction = "31c86406-25a2-439a-8fa1-3ada878d7eca";
        public const string SetupKeywordsRestAction = "96d3d14f-2d92-4629-ba7c-70a24a00c8a9";
        public const string SetupKeywordsDeleteRestAction = "6c4d107d-4f3a-4b22-8b3b-b52274185d1d";
        public const string SetupKeywordsMergeRestAction = "b70ec033-0e4a-444a-81bf-39b1bdac7c62";
        public const string SetupLibraryRestAction = "76789b79-742d-441d-b4c9-064f77bafbe9";

        #endregion

        #region Jobs

        /// <summary>Service Job "Photo Gallery Pro: Process Photos".</summary>
        public const string ProcessPhotosJob = "60c39abc-c0c0-45b1-a7cb-f835a7147c44";

        #endregion

        #region Lava Application

        /// <summary>Lava Application "PhotoGalleryPro", slug photo-gallery-pro.</summary>
        public const string LavaApplication = "2a7c26da-efbd-4c5f-9076-be99525d7be5";

        public const string BrowseEndpoint = "c9e5e779-9547-4fe4-ae73-12425f9046b0";
        public const string DetailEndpoint = "047c3d33-9908-4a6d-8740-3e6e55d6a050";
        public const string UpdateEndpoint = "b42fb6e9-829e-43a3-9110-2ad4e036ded6";
        public const string RateEndpoint = "73e6d2d6-9d63-49d4-9c02-0b64e52702fb";
        public const string DeleteEndpoint = "823d35e7-e774-42f2-8d8c-b3a8d2a11f23";
        public const string RestoreEndpoint = "49a29b59-2583-46f4-ae5f-57a63b88d233";
        /// <summary>Endpoint batch (POST, migration 8): adds or removes keywords, audience and events on many photos, sets Public.</summary>
        public const string BatchEndpoint = "779962a7-afb9-444d-a20a-2bca4973793e";
        /// <summary>Endpoint duplicates (POST, migration 19): photos already in the gallery with the same file names, checked before upload.</summary>
        public const string DuplicatesEndpoint = "6f71bfa0-bfef-4241-a182-aca6a32df661";
        /// <summary>Endpoint favorite (POST, migration 20): adds or removes the current person's favorite on a photo.</summary>
        public const string FavoriteEndpoint = "88a03d91-55f5-4d5c-847c-a39c6d5de1ef";

        /// <summary>Endpoint "flag" (Application View): anyone who can browse flags a photo.</summary>
        public const string FlagEndpoint = "89dd02e2-6c21-466c-ba9d-0eb5352a4291";

        /// <summary>Endpoint "unflag" (Application Edit): clears a photo's flag.</summary>
        public const string UnflagEndpoint = "a19e6955-35af-40cc-940f-4d1464820ffd";

        public const string AppExecuteViewEditorsAuth = "1c380856-1816-4622-9235-fdbd65c19c4d";
        public const string AppExecuteViewRockAdminAuth = "9647a694-56d1-481a-b960-b41b491cee13";
        public const string AppExecuteViewAdminsAuth = "16fc355b-1c82-4a4d-8cb9-9f9746784e81";
        public const string AppExecuteEditEditorsAuth = "2526bb3e-77b5-4dc0-884d-aac27f1fad12";
        public const string AppExecuteEditRockAdminAuth = "52ec52d0-2f7e-4d85-85df-cc24eca37750";
        public const string AppExecuteEditAdminsAuth = "0b0cc08b-f9bf-4517-96e4-8ba78ee269e7";
        public const string AppViewAdminsAuth = "af41f7f9-8429-4331-8ddb-c1608a0c4909";
        public const string AppEditAdminsAuth = "205566d6-ace9-4a72-b423-1fe7863a4179";
        public const string AppAdministrateAdminsAuth = "44d6e243-5372-4e3a-a851-aaf8aefd3382";

        // Default roles (migration 10). Browse and download: Rock Administrators, Web Administrators,
        // Staff Workers, Staff Like Workers. Upload and edit: Rock Administrators, Web Administrators.
        public const string AppExecuteViewWebAdminsAuth = "9eb2cb21-3078-4ce1-be7c-a65422f89899";
        public const string AppExecuteViewStaffAuth = "f41618b1-80e3-49ed-bde1-5529c7dc3239";
        public const string AppExecuteViewStaffLikeAuth = "dd7da011-e256-4ae6-a8f0-c44814c9206b";
        public const string AppExecuteEditWebAdminsAuth = "ef9e36a9-64ba-4708-952e-f9ba3b70f1f6";
        public const string ProEditWebAdminsAuth = "6495f951-b233-4da8-a853-9ea09bf645f4";
        public const string KeywordsEditAdminsAuth = "dc2bfa2f-53e5-49da-88f1-28a0de90c53d";
        public const string KeywordsEditWebAdminsAuth = "60e0ba1f-1b29-421f-99b8-47c425bcbe33";
        public const string DownloadViewWebAdminsAuth = "4eabbf82-763d-4ba3-a766-b8467b78b51b";

        #endregion

        #region Gallery page

        /// <summary>
        /// Dev page 42049, made by hand before the plugin made its own page. Only migration 6
        /// uses it (it adds nothing where the page doesn't exist); migration 9 moves the block off it.
        /// </summary>
        public const string LegacyDevGalleryPage = "c2e789a3-1f2d-4e9f-80ef-5b325934293f";

        /// <summary>"Photo Gallery Pro" page under Rock's Tools page (migration 9), route photo-gallery.</summary>
        public const string GalleryPage = "6bbd7879-09f1-4208-8d4b-55675b13dc10";
        public const string GalleryPageRoute = "c0e41a7f-6e80-49a6-ad9a-e8f2e4a9ffe8";

        /// <summary>Rock's "Intranet > Tools" page (a core page, not in Rock.SystemGuid.Page). The gallery
        /// page goes under it; if an install has deleted it, under Rock's Tools page instead.</summary>
        public const string IntranetToolsPage = "164c7a7f-8c55-4e20-b582-d84d83174f2c";

        public const string GalleryViewAdminsAuth = "f8c51d83-25e0-4622-8147-61316a2ee975";
        public const string GalleryViewWebAdminsAuth = "6efbe523-6f15-40f1-9109-d34785d7202d";
        public const string GalleryViewStaffAuth = "b29960cd-5f06-420f-bccc-7bb62abbe65d";
        public const string GalleryViewStaffLikeAuth = "0fa40ce8-1ec5-42e0-a0c9-7cee00954fb2";
        public const string GalleryViewDenyAllAuth = "5d39ee78-48a4-4b39-bfe2-097c985654cc";

        /// <summary>Lava Application Content block on the gallery page.</summary>
        public const string GalleryBlock = "74aff5f1-3420-4dcf-94f9-04a5f2369053";

        /// <summary>Rock's Lava Application Content block type.</summary>
        public const string LavaApplicationContentBlockType = "9d863719-3e92-8681-4ddc-de63acefedf1";

        #endregion

        #region Downloads (migration 7)

        /// <summary>REST action Download: logs an interaction, then hands the chosen size to GetFile/GetImage.</summary>
        public const string DownloadRestAction = "63070a0b-db4a-45a5-bfd9-7a98cc0849c2";

        /// <summary>Shared event galleries (migration 26): guests unlock with the event's password.</summary>
        public const string ShareUnlockRestAction = "e100b56c-07db-40da-96e2-2169e34477f7";
        public const string SharePhotosRestAction = "7ae6fbf4-5552-4265-9f6a-bfb9392662c1";
        public const string ShareDownloadRestAction = "ad123887-11b9-4fdc-9ee1-22f17783893f";
        public const string ShareSettingsRestAction = "da6c2127-61cb-49d9-bd53-4f6d9d140d5c";
        public const string ShareSettingsSaveRestAction = "290fc8e9-abd1-4cf7-871b-33e5beda5d35";
        public const string SetupSharePageRestAction = "607c6567-3efd-4577-a3df-334f2483532c";
        public const string ReplaceRestAction = "be9bfa4a-0890-4146-9afb-1cdb22837f5a";
        public const string ReplaceUndoRestAction = "a9b41da6-abac-47c7-85d9-40063d6a4f28";

        /// <summary>Event Item Occurrence attributes for sharing (migration 26).</summary>
        public const string ShareEnabledAttribute = "8784f468-162e-4809-8e50-bc0b1e2adb14";
        public const string SharePasswordAttribute = "587225c6-7070-4e94-ba4e-4a37593e9a79";
        public const string ShareUntilAttribute = "746dc6b4-6e8e-454f-be92-a10b3a3658b1";

        /// <summary>Event Item Occurrence attribute: shared but left off the photoshare list (migration 28).</summary>
        public const string ShareUnlistedAttribute = "14be5749-9bad-4ff2-b2bc-c09037ac6afa";

        /// <summary>Interaction channel "Photo Gallery Pro Downloads": one component per photo, one interaction per download.</summary>
        public const string DownloadInteractionChannel = "07ac777b-4939-4f47-8f8f-d9f4a7eb5517";

        /// <summary>Internal page "Photo Download" (route photo-download/{PhotoGuid}), hidden from navigation.
        /// Its View security also decides who may call the Download action.</summary>
        public const string DownloadPage = "4fa62016-abf9-4cfb-9b57-45731b2e0527";
        public const string DownloadPageRoute = "7ae92851-f86d-401b-be4a-0292241a7766";
        public const string DownloadBlock = "2aea5a90-2fd0-449c-8997-b5050e5e6e42";
        public const string DownloadHtmlContent = "5735dc6a-d06c-418f-94e6-dbb8bc2f8c38";

        public const string DownloadViewAdminsAuth = "2bbb9ab8-5970-40d0-9d55-ffbdca067d8b";
        public const string DownloadViewStaffAuth = "65f31aa2-ddbd-47e1-8452-8cfef42966b1";
        public const string DownloadViewStaffLikeAuth = "975141cf-44b9-4f0c-a913-9a91354bc0ea";
        public const string DownloadViewDenyAllAuth = "683c9f5b-fae7-4d59-a554-18f489fd3629";

        #endregion

        #region Setup page (migration 12)

        /// <summary>"Photo Gallery Pro Setup" page under the gallery page, route photo-gallery/setup. Its View
        /// security also decides who may call the Setup REST actions (Rock Administrators by default).</summary>
        public const string SetupPage = "207d70a8-c435-4c5e-b209-ab86394de57e";
        public const string SetupPageRoute = "b10a8d47-525f-4c70-8476-dcb34124816c";

        /// <summary>Rock's Admin Tools > Installed Plugins page (core page, not in Rock.SystemGuid.Page).</summary>
        public const string InstalledPluginsPage = "5B6DBC42-8B03-4D15-8D92-AAFA28FD8616";
        public const string SetupBlock = "26083bc3-d171-4bec-8238-c1ac6a6b5ff0";
        public const string SetupHtmlContent = "6fa43acf-657f-4169-86ce-5225540d5123";
        public const string SetupViewAdminsAuth = "d280306d-5bc0-412e-b228-47eee156ac87";
        public const string SetupViewDenyAllAuth = "8de29958-ed19-453c-bfd0-729c615f2706";

        #endregion

        #region Insert from Gallery (migration 15)

        /// <summary>Site-level HTML Content block in the internal site's Header zone that loads web/picker.js.</summary>
        public const string PickerLoaderBlock = "14d6e1d2-33c1-493f-b7e1-aa4dad8d7ef0";
        public const string PickerLoaderHtmlContent = "277bd00b-8526-4ce5-ad43-de77de2150a8";

        #endregion

        #region Photo attribute (migration 22)

        /// <summary>Field type "Photo Gallery Pro Photo": an attribute that holds one gallery photo's Guid.</summary>
        public const string PhotoFieldType = "3321fd16-de9a-4089-a6fc-e70088154c10";

        #endregion

        #region Lava shortcodes (migration 16)

        public const string PhotoShortcode = "1f7410ea-3c05-420b-986e-677cf257cdcd";
        public const string PhotoBentoShortcode = "fc790659-d6e4-46b0-9665-dd95bc8224d1";
        public const string PhotoBannerShortcode = "61a14a18-de8b-418b-a1a0-d6edc611fee4";

        /// <summary>The public gallery shortcode (migration 17).</summary>
        public const string PhotoGalleryShortcode = "a1aa03a6-d32a-4439-a9f1-cfc8fb4d01e0";
        public const string PhotoUploadShortcode = "8032b48a-d77f-4da9-8a31-fb266a83eeec";

        /// <summary>The password-protected event gallery shortcode, photoshare (migration 26).</summary>
        public const string PhotoShareShortcode = "d25b180b-59d4-4d91-b0f9-9d4786c660a2";

        /// <summary>Rock's HTML Content block type.</summary>
        public const string HtmlContentBlockType = "19B61D65-37E3-459F-A44F-DEF0089118A3";

        #endregion
    }

    /// <summary>
    /// Attribute keys. The Pgp prefix keeps them visibly apart from the v1 gallery's keys.
    /// </summary>
    public static class AttributeKey
    {
        public const string Keywords = "PgpKeywords";
        public const string Audience = "PgpAudience";
        public const string Rating = "PgpRating";
        public const string IsPublic = "PgpIsPublic";
        public const string DateTaken = "PgpDateTaken";
        public const string Thumbnail = "PgpThumbnail";
        public const string MidRes = "PgpMidRes";
        public const string Status = "PgpStatus";
        public const string StatusDetail = "PgpStatusDetail";

        /// <summary>Flag: reason key (consent, participation, outdated, quality, duplicate, other); blank = not flagged.</summary>
        public const string FlagReason = "PgpFlagReason";
        public const string FlagNote = "PgpFlagNote";
        public const string FlaggedBy = "PgpFlaggedBy";
        public const string FlaggedDateTime = "PgpFlaggedDateTime";

        /// <summary>Photographer: a PersonAlias GUID (Person field type).</summary>
        public const string Photographer = "PgpPhotographer";

        /// <summary>On an Event Item Occurrence: share its photos with guests (Boolean).</summary>
        public const string ShareEnabled = "PgpShareEnabled";

        /// <summary>On an Event Item Occurrence: hide it from the photoshare list; its link still opens it (Boolean).</summary>
        public const string ShareUnlisted = "PgpShareUnlisted";

        /// <summary>On an Event Item Occurrence: the password guests type (plain text; editors give it out). Blank: no password.</summary>
        public const string SharePassword = "PgpSharePassword";

        /// <summary>On an Event Item Occurrence: last day the photos are shared (Date; blank = no end).</summary>
        public const string ShareUntil = "PgpShareUntil";

        /// <summary>On a resized file: the GUID of the original it was made from.</summary>
        public const string Source = "PgpSource";

        /// <summary>On a resized file: "thumb" or "mid".</summary>
        public const string Rendition = "PgpRendition";
    }

    /// <summary>
    /// RelatedEntity purpose keys. A photo (BinaryFile, source) links to an Event Item
    /// Occurrence (target) with one row per pair; the web files use the same literal.
    /// Two photos the setup page's Cleanup tab marked "Not duplicates" have one row, source
    /// the photo with the lower Id, target the other (both BinaryFile).
    /// </summary>
    public static class RelatedEntityPurposeKey
    {
        public const string EventOccurrence = "PHOTO-GALLERY-PRO-EVENT";
        public const string NotDuplicate = "PHOTO-GALLERY-PRO-NOT-DUPLICATE";

        /// <summary>A photo chosen as an occurrence's cover (one row per occurrence; set from the details panel).</summary>
        public const string EventCover = "PHOTO-GALLERY-PRO-EVENT-KEY";
    }

    /// <summary>
    /// Following purpose keys. A person's favorite photo is a Following row (EntityType
    /// BinaryFile, the person's primary alias) with this key, so it stays out of Rock's own
    /// following features; the web files use the same literal.
    /// </summary>
    public static class FollowingPurposeKey
    {
        public const string Favorite = "PHOTO-GALLERY-PRO-FAVORITE";
    }
}
