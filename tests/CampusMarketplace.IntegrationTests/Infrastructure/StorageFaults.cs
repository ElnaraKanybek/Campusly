using CampusMarketplace.Data.Storage;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Lets a test make the private profile-picture store fail the way a broken disk or share would.
    // The message deliberately contains a path and a credential-looking string so tests can prove neither reaches a caller.
    public sealed class StorageFaults
    {
        public const string LeakyMessage = @"Could not write \fileserver01\campusly-private\avatars; account=svc_campusly password=hunter2";

        public volatile bool FailSave;
        public volatile bool FailOpen;

        public void Clear()
        {
            FailSave = false;
            FailOpen = false;
        }
    }

    public sealed class FaultableFileStorage(IFileStorage inner, StorageFaults faults) : IFileStorage
    {
        public Task Save(Guid ownerId, string storedFileName, Stream content)
        {
            return faults.FailSave ? throw new IOException(StorageFaults.LeakyMessage) : inner.Save(ownerId, storedFileName, content);
        }

        public Stream? Open(Guid ownerId, string storedFileName)
        {
            return faults.FailOpen ? throw new IOException(StorageFaults.LeakyMessage) : inner.Open(ownerId, storedFileName);
        }

        public Task Delete(Guid ownerId, string storedFileName)
        {
            return inner.Delete(ownerId, storedFileName);
        }
    }
}
