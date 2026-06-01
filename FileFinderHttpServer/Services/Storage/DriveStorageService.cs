using FileFinderHttpServer.Models;
using FileFinderHttpServer.Options;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services.Google;
using Google.Apis.Drive.v3;
using Google.Apis.Drive.v3.Data;
using System.IO;
using System.Linq;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace FileFinderHttpServer.Services.Storage;

public sealed class DriveStorageService
{
    private readonly GoogleDriveServiceFactory _factory;
    private readonly GoogleOptions _options;

    public DriveStorageService(GoogleDriveServiceFactory factory, GoogleOptions options)
    {
        _factory = factory;
        _options = options;
    }

    public async Task<string> UploadBlobAsync(UsersRepository.UserRow user, Stream content, string fileName, string contentType, CancellationToken ct)
    {
        var (drive, workspace) = await GetDriveAndWorkspaceAsync(user, ct);
        var fileMetadata = new DriveFile
        {
            Name = fileName,
            Parents = new[] { workspace.BlobsFolderId }
        };

        var request = drive.Files.Create(fileMetadata, content, string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        request.ChunkSize = _options.UploadChunkSizeBytes;
        request.Fields = "id";
        await request.UploadAsync(ct);
        return request.ResponseBody?.Id ?? throw new InvalidOperationException("Failed to upload file to Drive");
    }

    public async Task DownloadBlobAsync(UsersRepository.UserRow user, string fileId, Stream destination, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        var request = drive.Files.Get(fileId);
        var progress = await request.DownloadAsync(destination, ct);
        if (progress.Exception != null)
            throw progress.Exception;
    }

    public async Task DeleteBlobAsync(UsersRepository.UserRow user, string fileId, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        await drive.Files.Delete(fileId).ExecuteAsync(ct);
    }

    public async Task<string> UploadIndexAsync(UsersRepository.UserRow user, Stream content, string fileName, CancellationToken ct)
    {
        var (drive, workspace) = await GetDriveAndWorkspaceAsync(user, ct);
        var fileMetadata = new DriveFile
        {
            Name = fileName,
            Parents = new[] { workspace.IndexesFolderId }
        };
        var request = drive.Files.Create(fileMetadata, content, "application/zip");
        request.Fields = "id";
        await request.UploadAsync(ct);
        return request.ResponseBody?.Id ?? throw new InvalidOperationException("Failed to upload index");
    }

    public async Task DownloadIndexAsync(UsersRepository.UserRow user, string fileId, Stream destination, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        var request = drive.Files.Get(fileId);
        var progress = await request.DownloadAsync(destination, ct);
        if (progress.Exception != null)
            throw progress.Exception;
    }

    public async Task DeleteIndexAsync(UsersRepository.UserRow user, string fileId, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        await drive.Files.Delete(fileId).ExecuteAsync(ct);
    }

    public async Task<UserDriveWorkspace> EnsureWorkspaceAsync(UsersRepository.UserRow user, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        return await EnsureWorkspaceInternalAsync(drive, user, ct);
    }

    private async Task<(DriveService Drive, UserDriveWorkspace Workspace)> GetDriveAndWorkspaceAsync(UsersRepository.UserRow user, CancellationToken ct)
    {
        var drive = await _factory.CreateAsync(user, ct);
        var workspace = await EnsureWorkspaceInternalAsync(drive, user, ct);
        return (drive, workspace);
    }

    private async Task<UserDriveWorkspace> EnsureWorkspaceInternalAsync(DriveService drive, UsersRepository.UserRow user, CancellationToken ct)
    {
        var root = await EnsureFolderAsync(drive, $"user-{user.Id}", null, true, ct);
        var blobs = await EnsureFolderAsync(drive, "blobs", root, false, ct);
        var indexes = await EnsureFolderAsync(drive, "indexes", root, false, ct);
        return new UserDriveWorkspace(root, blobs, indexes);
    }

    private static async Task<string> EnsureFolderAsync(DriveService drive, string name, string? parentId, bool parentIsAppData, CancellationToken ct)
    {
        var listRequest = drive.Files.List();
        listRequest.Q = $"name = '{name}' and mimeType = 'application/vnd.google-apps.folder' and trashed = false and {(parentIsAppData ? "'appDataFolder' in parents" : $"'{parentId}' in parents")}";
        listRequest.Fields = "files(id,name)";
        listRequest.PageSize = 1;
        listRequest.Spaces = parentIsAppData ? "appDataFolder" : "drive";
        var result = await listRequest.ExecuteAsync(ct);
        var existing = result.Files?.FirstOrDefault();
        if (existing != null)
            return existing.Id;

        var file = new DriveFile
        {
            Name = name,
            MimeType = "application/vnd.google-apps.folder",
            Parents = parentIsAppData ? new[] { "appDataFolder" } : new[] { parentId! }
        };
        var create = drive.Files.Create(file);
        create.Fields = "id";
        var created = await create.ExecuteAsync(ct);
        return created.Id;
    }
}
