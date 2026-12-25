using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc cref="IOperationEvidencePhotoStorageService" />
public class OperationEvidencePhotoStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants, IImagePreviewQueue? previews = null)
    : RecordPhotoStorageService(env, options.Value, options.Value.OperationEvidencePath, ImageKinds.OperationEvidence, variants, previews), IOperationEvidencePhotoStorageService;
