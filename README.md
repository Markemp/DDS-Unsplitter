# DDS-Unsplitter

A utility for combining split DDS (DirectDraw Surface) texture files, specifically designed for 
handling CryEngine texture formats.

## Overview

DDS-Unsplitter combines split DDS texture files back into their original form. It's particularly useful 
for working with CryEngine textures where a single texture might be split into multiple files 
(a header file and several mipmap files), including DDS cubemaps.

For DDNA files with the gloss channel in the alpha layer, the unsplitter will take the texture and
create 2 separate textures: one with the normal map and a second with the gloss details.  The gloss
texture will have `_gloss` appended to the file name, prior to the extension.  For example, if you
convert the file `texture_ddna.dds`, you will end up with a `texture_ddna.dds` file with the normal data 
and a `texture_ddna_gloss.dds` file.


### Features

- Combines split DDS files into a single file
- Handles both standard DDS and DXT10 formats
- Preserves CryEngine-specific formatting
- Option for safe file handling (prevents overwriting originals)
- Properly handles DDS cubemaps and signed distance fields (SDF) files
- Converts DDNA (split normal and gloss textures) into a pair of files
- Writes the gloss of unsplit DDNA files that carry it attached after their mips (Kingdom Come: Deliverance 2's material atlas) as `_gloss.dds`; the normal map is left whole
- Converts BC4/BC5 SNORM textures to UNORM without re-encoding (only block endpoints change, within 1/255) so tools without SNORM support, such as Blender, can read them. Already-combined files are converted too.

## Installation

### Option 1: NuGet Package (Library)
Install the library in your .NET project:
```bash
dotnet add package DDSUnsplitter
```

### Option 2: Download Release (Executable)
1. Go to the [Releases](../../releases) page
2. Download the latest release's executable
3. Place it wherever you want to use it (no installation required).
4. Add the executable to your system PATH for easy access.

### Option 3: Build from Source
1. Clone the repository
2. Open the solution in Visual Studio
3. Build the solution
4. Find the executable in the bin directory

## Usage

### Command Line Tool

Basic usage:
```bash
DDS-Unsplitter.exe <filename> [options]
```

#### Parameters
- `filename`: The base name of the split DDS files to combine. Can be:
  - Full path: `D:\depot\textures\file.dds`
  - Relative path: `.\file.dds`
  - Just filename: `file.dds` (will use current directory)
  - Extension is optional

#### Options
- `-s, --safe`: Prevents overwriting original files by adding '.combined' before the extension
- `-c, --clean`: Deletes the split files (`.dds.0`, `.dds.1`, `.dds.a`...) once the texture is combined and checked to be complete. This includes the original header, so the only way back is to extract the texture again. Can't be used with `--safe`

The exit code is 0, or 1 if something went wrong.

#### Examples
```bash
# Basic usage
DDS-Unsplitter.exe texture.dds

# Use safe mode
DDS-Unsplitter.exe texture.dds --safe

# Without extension
DDS-Unsplitter.exe texture -s

# Leave only the combined texture
DDS-Unsplitter.exe texture.dds --clean

# With full path
DDS-Unsplitter.exe C:\game\textures\texture.dds
```

### Library Usage

When using the NuGet package in your .NET projects:

```csharp
using DDSUnsplitter.Library;

// Combine split DDS files
string combinedFilePath = DDSUnsplitter.Combine("path/to/texture.dds");

// Use safe mode to prevent overwriting originals
string safeCombinedPath = DDSUnsplitter.Combine("path/to/texture.dds", useSafeName: true);

// Custom identifier for safe mode
string customCombinedPath = DDSUnsplitter.Combine(
    "path/to/texture.dds", 
    useSafeName: true, 
    combinedFileNameIdentifier: "merged"
);
```

#### API Reference

- `DDSUnsplitter.Combine(string baseFileName, bool useSafeName = false, string combinedFileNameIdentifier = "combined")`: Main method to combine split DDS files
- `DDSUnsplitter.DeletePieces(string baseFileName)`: Deletes the files a texture was combined from. Throws, deleting nothing, if the combined texture isn't complete

### Notes
- Split files should be in the same directory
- Files should be numbered sequentially (.0, .1, .2, etc.)
- By default, it will overwrite the .dds file with the combined version and save the original file with a .0 extension
- If a file has already been combined, it will be skipped
- **No header file?** Every texture needs its header (`.dds` or `.dds.0`) beside its pieces, and some games keep the two in different `.pak` files. Kingdom Come: Deliverance II has most headers in the packs starting with `IPL_`: to combine textures from `Textures-part*.pak`, extract `IPL_Textures-part*.pak` into the same folder too

## File Format Support

The utility handles several DDS format variants:
- Standard DDS files
- DXT10 format files
- ATI2/BC5 normal maps

## Contributing

Interested in contributing? Please read our [Contributing Guidelines](https://github.com/Markemp/DDS-Unsplitter/blob/main/CONTRIBUTING.md).

## Code Signing Policy

Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org). Releases so far are unsigned: signing starts once SignPath Foundation accepts this project.

| Role | Members |
|------|---------|
| Committers and reviewers | [Markemp](https://github.com/Markemp) |
| Approvers | [Markemp](https://github.com/Markemp) |

**Privacy policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See also the [Heffay Presents Privacy Policy](https://www.heffaypresents.com/Privacy).

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/Markemp/DDS-Unsplitter/blob/main/LICENSE) file for details.

## Acknowledgments

- Thanks to the DDS file format documentation from Microsoft
- Thanks to the CryEngine community for format information
