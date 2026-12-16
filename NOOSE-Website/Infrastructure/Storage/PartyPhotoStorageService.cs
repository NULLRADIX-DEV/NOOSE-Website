using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc cref="IPartyPhotoStorageService" />
public class PartyPhotoStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants)
    : RecordPhotoStorageService(env, options.Value, options.Value.PartiesPath, ImageKinds.Parties, variants), IPartyPhotoStorageService;
