using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Services.Tasks;
using SkiaSharp;
using System;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notebooks
{
    public class NotebookPictureService : INotebookPictureService
    {
        // Twice as large as the largest place where it is shown, for sharp screens
        private const int SIZE = 128;
        // A small file can have an image that doesn't fit in memory
        private const long MAX_PIXELS = 100_000_000;

        private readonly INotebookService _notebookService;
        private readonly IRepository<Picture> _pictureRepository;
        private readonly ContentStore _contentStore;

        public NotebookPictureService(INotebookService notebookService, IRepository<Picture> pictureRepository, ContentStore contentStore)
        {
            _notebookService = notebookService;
            _pictureRepository = pictureRepository;
            _contentStore = contentStore;
        }

        public async Task<bool> SetPicture(Notebook notebook, byte[] content)
        {
            var (small, mimeType) = MakeSmall(content);
            if (small == null)
                return false;

            var picture = new Picture
            {
                MimeType = mimeType,
                ObjectId = notebook.Id,
                Size = small.Length,
            };
            picture.PictureBinary = await _contentStore.Add(picture.Id, small);
            _ = await _pictureRepository.InsertAsync(picture);
            await ChangePicture(notebook, picture.Id);

            return true;
        }

        public async Task<Picture> GetPicture(Notebook notebook)
        {
            var picture = string.IsNullOrEmpty(notebook.PictureId) ? null : await _pictureRepository.GetByIdAsync(notebook.PictureId);
            if (picture != null)
                picture.PictureBinary = await _contentStore.Read(picture.Id, picture.PictureBinary);
            return picture;
        }

        public async Task RemovePicture(Notebook notebook)
        {
            if (!string.IsNullOrEmpty(notebook.PictureId))
                await ChangePicture(notebook, null);
        }

        private async Task ChangePicture(Notebook notebook, string pictureId)
        {
            var oldId = notebook.PictureId;
            notebook.PictureId = pictureId;
            await _notebookService.UpdateNotebook(notebook);

            if (!string.IsNullOrEmpty(oldId))
            {
                await _pictureRepository.DeleteManyAsync(x => x.Id == oldId);
                _contentStore.Delete([oldId]);
            }
        }

        /// <summary>
        /// The middle of the image as a small square, or null when it can't be read
        /// </summary>
        private static (byte[] Content, string MimeType) MakeSmall(byte[] content)
        {
            using var data = SKData.CreateCopy(content);
            using var codec = SKCodec.Create(data);
            if (codec == null || codec.Info.Width < 1 || codec.Info.Height < 1 || (long)codec.Info.Width * codec.Info.Height > MAX_PIXELS)
                return default;

            // JPEG can skip most of the work for a small one
            var scale = Math.Min(1f, 2f * SIZE / Math.Min(codec.Info.Width, codec.Info.Height));
            var size = codec.GetScaledDimensions(scale);
            using var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            // Incomplete: the end of the file is missing, but the part before it can be shown
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
                return default;

            using var image = SKImage.FromBitmap(bitmap);
            using var surface = SKSurface.Create(new SKImageInfo(SIZE, SIZE, SKColorType.Rgba8888, SKAlphaType.Premul));
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.Translate(SIZE / 2f, SIZE / 2f);
            TurnUpright(surface.Canvas, codec.EncodedOrigin);

            var side = Math.Min(size.Width, size.Height);
            surface.Canvas.DrawImage(
                image,
                SKRect.Create((size.Width - side) / 2f, (size.Height - side) / 2f, side, side),
                SKRect.Create(-SIZE / 2f, -SIZE / 2f, SIZE, SIZE),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

            using var result = surface.Snapshot();
            var isOpaque = codec.Info.AlphaType == SKAlphaType.Opaque;
            using var encoded = result.Encode(isOpaque ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, 88);
            return (encoded.ToArray(), isOpaque ? "image/jpeg" : "image/png");
        }

        /// <summary>
        /// Phones store photos the way the camera was held, with a note of how to turn them
        /// </summary>
        private static void TurnUpright(SKCanvas canvas, SKEncodedOrigin origin)
        {
            if (origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom)
                canvas.RotateDegrees(90);
            else if (origin is SKEncodedOrigin.LeftBottom)
                canvas.RotateDegrees(270);
            else if (origin is SKEncodedOrigin.BottomRight)
                canvas.RotateDegrees(180);

            if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.RightBottom)
                canvas.Scale(-1, 1);
            else if (origin is SKEncodedOrigin.BottomLeft or SKEncodedOrigin.LeftTop)
                canvas.Scale(1, -1);
        }
    }
}
