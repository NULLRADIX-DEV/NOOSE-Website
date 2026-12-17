using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc cref="IDrugRoutePhotoStorageService" />
public class DrugRoutePhotoStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants, IImagePreviewQueue? previews = null)
    : RecordPhotoStorageService(env, options.Value, options.Value.DrugRoutesPath, ImageKinds.DrugRoutes, variants, previews), IDrugRoutePhotoStorageService;
