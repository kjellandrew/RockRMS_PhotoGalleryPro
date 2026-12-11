using System.ComponentModel;
using System.Threading;

using Rock;
using Rock.Attribute;
using Rock.Jobs;

using dev.uplands.PhotoGalleryPro.Processing;

namespace dev.uplands.PhotoGalleryPro.Jobs
{
    /// <summary>
    /// Makes the thumbnail and mid-res files for new Photo Gallery Pro photos.
    /// Runs on its schedule and is also started by the gallery right after an upload
    /// (POST api/dev_uplands/PhotoGalleryPro/Process); the two never run at the same time.
    /// </summary>
    [DisplayName( "Photo Gallery Pro: Process Photos" )]
    [Description( "Makes the thumbnail and mid-res files for new Photo Gallery Pro photos, one photo at a time." )]

    [IntegerField( "Max Megapixels",
        Description = "Photos larger than this are marked Failed without being opened. Decoding takes about 3 MB of memory per megapixel.",
        IsRequired = true,
        DefaultIntegerValue = PhotoProcessor.DefaultMaxMegapixels,
        Key = "MaxMegapixels",
        Order = 0 )]
    public class ProcessPhotos : RockJob
    {
        public override void Execute()
        {
            var maxMegapixels = GetAttributeValue( "MaxMegapixels" ).AsIntegerOrNull() ?? PhotoProcessor.DefaultMaxMegapixels;

            var result = PhotoProcessor.RunPending( maxMegapixels, CancellationToken.None );

            Result = result.ToString();
        }
    }
}
