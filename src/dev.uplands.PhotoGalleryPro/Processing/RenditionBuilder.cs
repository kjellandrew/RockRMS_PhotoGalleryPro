using System;
using System.IO;

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace dev.uplands.PhotoGalleryPro.Processing
{
    /// <summary>
    /// One generated file, ready to store.
    /// </summary>
    internal sealed class Rendition
    {
        public byte[] Content { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string MimeType { get; set; }
        public string Extension { get; set; }
    }

    /// <summary>
    /// What <see cref="RenditionBuilder.Build"/> made from one original.
    /// </summary>
    internal sealed class RenditionSet
    {
        /// <summary>Original size after EXIF rotation.</summary>
        public int SourceWidth { get; set; }
        public int SourceHeight { get; set; }

        /// <summary>Null when the original's long edge is <see cref="RenditionBuilder.MidResLongEdge"/> or less.</summary>
        public Rendition MidRes { get; set; }

        public Rendition Thumbnail { get; set; }
    }

    /// <summary>
    /// ImageSharp calls live here and in <see cref="MetadataReader"/> (headers only), so a Rock
    /// upgrade that changes ImageSharp touches two files.
    /// </summary>
    internal static class RenditionBuilder
    {
        public const int MidResLongEdge = 3840;
        public const int MidResQuality = 60;
        public const int ThumbnailLongEdge = 512;
        public const int ThumbnailQuality = 50;

        // Own configuration: a capped buffer pool and at most two threads, so one
        // large photo cannot take over the web server's memory or CPU.
        private static readonly Configuration Config = CreateConfiguration();

        /// <summary>The plugin's ImageSharp configuration, shared with <see cref="MetadataReader"/>.</summary>
        public static Configuration Configuration
        {
            get { return Config; }
        }

        private static Configuration CreateConfiguration()
        {
            var config = Configuration.Default.Clone();
            config.MaxDegreeOfParallelism = Math.Max( 1, Math.Min( 2, Environment.ProcessorCount ) );
            config.MemoryAllocator = MemoryAllocator.Create( new MemoryAllocatorOptions { MaximumPoolSizeMegabytes = 64 } );
            return config;
        }

        /// <summary>
        /// Returns pooled buffers to the system. Called after each batch.
        /// </summary>
        public static void ReleaseMemory()
        {
            Config.MemoryAllocator.ReleaseRetainedResources();
        }

        /// <summary>
        /// Decodes the original once, applies EXIF rotation, then shrinks it in place:
        /// first to the mid-res size (if larger), then to the thumbnail size.
        /// PNG and GIF originals give PNG renditions (keeps transparency); everything else gives JPEG.
        /// Renditions keep the ICC colour profile and drop all other metadata (EXIF, GPS, IPTC, XMP).
        /// </summary>
        public static RenditionSet Build( string path, long maxPixels )
        {
            IImageInfo info;
            IImageFormat format;
            try
            {
                using ( var stream = File.OpenRead( path ) )
                {
                    info = Image.Identify( Config, stream, out format );
                }
            }
            catch ( UnknownImageFormatException )
            {
                info = null;
                format = null;
            }

            if ( info == null || format == null )
            {
                throw new PhotoProcessingException( "This file type cannot be processed. Use JPEG, PNG, GIF, TIFF, BMP or WebP (HEIC and RAW are not supported)." );
            }

            var pixels = ( long ) info.Width * info.Height;
            if ( pixels > maxPixels )
            {
                throw new PhotoProcessingException( string.Format(
                    "The image is {0:0.#} megapixels; the limit is {1:0} megapixels (job setting Max Megapixels).",
                    pixels / 1000000d,
                    maxPixels / 1000000d ) );
            }

            var keepTransparency = format.Name == "PNG" || format.Name == "GIF";

            return keepTransparency
                ? Build<Rgba32>( path, true )
                : Build<Rgb24>( path, false );
        }

        private static RenditionSet Build<TPixel>( string path, bool png )
            where TPixel : unmanaged, IPixel<TPixel>
        {
            using ( var stream = File.OpenRead( path ) )
            using ( var image = Image.Load<TPixel>( Config, stream ) )
            {
                image.Mutate( x => x.AutoOrient() );

                image.Metadata.ExifProfile = null;
                image.Metadata.IptcProfile = null;
                image.Metadata.XmpProfile = null;

                var result = new RenditionSet
                {
                    SourceWidth = image.Width,
                    SourceHeight = image.Height
                };

                if ( Math.Max( image.Width, image.Height ) > MidResLongEdge )
                {
                    ShrinkTo( image, MidResLongEdge );
                    result.MidRes = Encode( image, MidResQuality, png );
                }

                if ( Math.Max( image.Width, image.Height ) > ThumbnailLongEdge )
                {
                    ShrinkTo( image, ThumbnailLongEdge );
                }

                result.Thumbnail = Encode( image, ThumbnailQuality, png );

                return result;
            }
        }

        private static void ShrinkTo<TPixel>( Image<TPixel> image, int longEdge )
            where TPixel : unmanaged, IPixel<TPixel>
        {
            image.Mutate( x => x.Resize( new ResizeOptions
            {
                Size = new Size( longEdge, longEdge ),
                Mode = ResizeMode.Max
            } ) );
        }

        private static Rendition Encode<TPixel>( Image<TPixel> image, int jpegQuality, bool png )
            where TPixel : unmanaged, IPixel<TPixel>
        {
            using ( var output = new MemoryStream() )
            {
                if ( png )
                {
                    image.Save( output, new PngEncoder { CompressionLevel = PngCompressionLevel.DefaultCompression } );
                }
                else
                {
                    image.Save( output, new JpegEncoder { Quality = jpegQuality } );
                }

                return new Rendition
                {
                    Content = output.ToArray(),
                    Width = image.Width,
                    Height = image.Height,
                    MimeType = png ? "image/png" : "image/jpeg",
                    Extension = png ? ".png" : ".jpg"
                };
            }
        }
    }

    /// <summary>
    /// A processing failure with a message meant for the editor (shown on the photo).
    /// </summary>
    internal sealed class PhotoProcessingException : Exception
    {
        public PhotoProcessingException( string message ) : base( message )
        {
        }
    }
}
