using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc cref="IInvestigationPhotoStorageService" />
public class InvestigationPhotoStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants, IImagePreviewQueue? previews = null)
    : RecordPhotoStorageService(env, options.Value, options.Value.InvestigationsPath, ImageKinds.Investigations, variants, previews), IInvestigationPhotoStorageService;
