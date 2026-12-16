using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc cref="IPersonGroupPhotoStorageService" />
public class PersonGroupPhotoStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants)
    : RecordPhotoStorageService(env, options.Value, options.Value.GroupsPath, ImageKinds.Groups, variants), IPersonGroupPhotoStorageService;
