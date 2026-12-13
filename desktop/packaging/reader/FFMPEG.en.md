# Video playback in Kaito

{playback} No executables are downloaded. Review any VideoDecoder folder left over from an earlier update separately.

## Historical record and provisional download notice

The Windows ZIPs marked with CRC in docs/legal/releases.csv contain both programs. Access to the complete corresponding source has not yet been established. We recommend suspending distribution of those archives and derived installers until this is resolved. Preserve copies and evidence. CRC is not cryptographic proof. Of 70 releases, 65 ZIP indexes were checked and 25 matched. The remaining packages require independent extraction. The script was introduced in a72f496 and changed sources in 04c8a31. Also review v5.2.9 artifacts even if the index has no match.

Both executables match between the 5.3.4 ZIP and the installed copy. SHA-256

{evidence}

[Gyan](https://www.gyan.dev/ffmpeg/builds/) identifies GPLv3. The static configuration enables GPL and version 3 and includes libraries such as x264 and x265. It does not list enable-nonfree. These options do not establish revisions, patches, licenses for each library, patents or the absence of restricted components. Tag n9.1 points to 74e4393595cf2b5857f0da925c4e0dd74ea306e5. This has not been verified as the distributor's actual revision.

### Remediation for each hash

1. Request the exact sources of FFmpeg and bundled dependencies, revisions, patches, notices and build and installation instructions from Gyan. Identify system library exceptions and reproduce the build in a clean environment. Check against each binary and document differences.
2. Under [GPLv3 §§1, 5, 6d and 8](https://www.gnu.org/licenses/gpl-3.0.html), prepare a complete archive for each hash and a manifest with source and executable hashes. Offer equivalent free access alongside each download, maintain it throughout distribution and verify anonymous downloads. Complete the following notice before resuming distribution — “FFmpeg and ffprobe GPLv3 · Corresponding source, dependencies, patches and build instructions [link verified by hash]”. A license and README alone do not prove compliance. Do not publish placeholder links. Consult rights holders and counsel about remediation even if packages are withdrawn.
3. Processes exchange arguments, video data and standard output. WirePulse does not link directly to libav. Review aggregation versus a combined work before drawing conclusions about obligations for our code. For future in-house builds, pin sources and scripts, evaluate an LGPL variant without GPL or nonfree components and review transitive licenses and relinking requirements if libraries are used. See the [FFmpeg guide](https://ffmpeg.org/legal.html). This does not replace historical sources.
