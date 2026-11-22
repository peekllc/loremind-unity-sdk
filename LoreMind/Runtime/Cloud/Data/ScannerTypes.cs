using System;

namespace Peek.LoreMind.Cloud.Data
{
    // ── Estimate ──────────────────────────────────────────────

    [Serializable]
    public class ScanEstimateFileInfo
    {
        public string filename;
        public long sizeBytes;
    }

    [Serializable]
    public class ScanEstimatePerFile
    {
        public string filename;
        public long sizeBytes;
        public int estimatedMicrocredits;
        public float estimatedCredits;
    }

    [Serializable]
    public class ScanEstimateResponse
    {
        public int estimatedMicrocredits;
        public float estimatedCredits;
        public float availableCredits;
        public ScanEstimatePerFile[] perFile;
        public string error;
        public string message;
    }

    // ── Archive Upload ─────────────────────────────────────────

    [Serializable]
    public class ArchiveManifestFile
    {
        public string filename;
        public string relativePath;
        public long sizeBytes;
        public string contentHash;
    }

    [Serializable]
    public class ArchiveSubmitResponse
    {
        public string jobId;
        public string status;
        public string uploadUrl;
        public int expiresIn;
        public int totalFiles;
        public float estimatedCredits;
        public string error;
        public string message;
    }

    [Serializable]
    public class ArchiveConfirmResponse
    {
        public string jobId;
        public string status;
        public int totalFiles;
        public float estimatedCredits;
        public string error;
        public string message;
    }

    // ── Job Status ────────────────────────────────────────────

    [Serializable]
    public class ScanExtractionSummary
    {
        public string id;
        public string name;
        public string category;
        public float confidence;
        public string[] suggestedTags;
        public string contentPreview;
        public string[] sourceFiles;
    }

    [Serializable]
    public class ScanFileStatus
    {
        public string id;
        public string filename;
        public string format;
        public string status;
        public int extractionCount;
    }

    [Serializable]
    public class ScanJobStatusResponse
    {
        public string jobId;
        public string status;
        public int totalFiles;
        public int completedFiles;
        public int failedFiles;
        public float estimatedCredits;
        public float actualCredits;
        public ScanFileStatus[] files;
        public ScanExtractionSummary[] extractions;
        public string createdAt;
        public string startedAt;
        public string completedAt;
        public string error;
        public string message;
    }

    // ── Job List ──────────────────────────────────────────────

    [Serializable]
    public class ScanJobSummary
    {
        public string id;
        public string status;
        public int totalFiles;
        public int completedFiles;
        public int failedFiles;
        public float estimatedCredits;
        public float actualCredits;
        public string createdAt;
        public string completedAt;
    }

    [Serializable]
    public class ScanJobListResponse
    {
        public ScanJobSummary[] jobs;
        public string error;
        public string message;
    }

    // ── Commit ────────────────────────────────────────────────

    [Serializable]
    public class ScanCommitRequest
    {
        public string jobId;
        public string[] extractionIds;
    }

    [Serializable]
    public class ScanCommittedDocument
    {
        public string documentId;
        public string name;
        public string[] tags;
    }

    [Serializable]
    public class ScanCommitResponse
    {
        public bool success;
        public ScanCommittedDocument[] documents;
        public int totalCreditsUsed;
        public string error;
        public string message;
    }

    // ── Rescan ────────────────────────────────────────────────

    [Serializable]
    public class ScanRescanFileHash
    {
        public string filename;
        public string contentHash;
    }

    [Serializable]
    public class ScanRescanChangedFile
    {
        public string filename;
        public string previousHash;
        public string currentHash;
    }

    [Serializable]
    public class ScanRescanResponse
    {
        public ScanRescanChangedFile[] changed;
        public string[] added;
        public string[] deleted;
        public string[] unchanged;
        public string error;
        public string message;
    }

    // ── Generic error response for HTTP error parsing ─────────

    [Serializable]
    public class ScanErrorResponse
    {
        public string error;
        public string message;
    }
}
