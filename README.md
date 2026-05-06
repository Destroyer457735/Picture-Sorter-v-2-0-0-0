# Picture-Sorter-v-2-0-0-0
A small program to sort many files into dated folder structure. Mainly created for images and includes options related to them.

Here's an example sorting over 1000 jpgs with blur detection
https://github.com/user-attachments/assets/59e03228-f58b-4769-8019-8ab5e11a0f92

Here's another example sorting a mix of files including HEIC files.
https://github.com/user-attachments/assets/f52729e0-3ae1-41d6-8661-bebd43cb8334

# Settings Overview
## Sorting Tab
<img width="328" height="298" alt="Screenshot 2026-05-06 124646" src="https://github.com/user-attachments/assets/9429f9c9-618a-4c9e-a3dc-e1dd04e3b08e" />
These options are required for sorting.
Includes the unsorted files path, and the destination path.

## General Tab
<img width="334" height="326" alt="Screenshot 2026-05-06 124932" src="https://github.com/user-attachments/assets/48f6dfa6-4afa-4e7b-9d9c-48e937cba1ef" />
Most of these options are optional except the sort method.

### Don't create empty folders
Self explanitory. If the sorting operation will create empty folders.
This option doesn't apply to the blurry and clear folders.

### Rename file if duplicate is found
If true it will rename duplicate file names.
Example: 
IMG2415.jpg becomes IMG2415 (0).jpg if a duplicate is found.

### Metadata sort method
Two options are available:
Created <- Extracts the date created when sorting.
Modified <- Extracts the date modified when sorting.

## Image Options
<img width="344" height="326" alt="Screenshot 2026-05-06 125922" src="https://github.com/user-attachments/assets/f58a2123-b956-4927-85fc-b37df8f614d2" />
These options apply to image files and are optional.

### Use image metadata when available
If the file is a image, use the date taken metadata directly from the image.

### Sort blurry images into seperate folder
NOTE: Will increase sort time and reduce performance if true.
If true the sorter will determine if the image is blurry by the variance threshold.
If it's blurry it will be moved into a "Blurry" folder.
Otherwise it will be moved into the "Clear" folder.

### Variance threshold
This is only used if "Sort blurry images into seperate folder" is enabled.
The threshold in which a folder is blurry. Higher means clearer.
You can click the "Select Image" button and select a image. It will input it's variance for you.

## Presets
<img width="445" height="466" alt="Screenshot 2026-05-06 130635" src="https://github.com/user-attachments/assets/a22fcfc2-fa27-412f-aa53-ed6e4892a546" />
You can save your settings in presets and load them later.
To do so select the "Add Current Settings as Preset" button and it will create a preset.
To save your settings directly to a preset, select the "Save Settings Here" button on the preset.
To load a preset, select the "Use Preset" button on the preset.
To remove a preset, select the "Destroy Preset" button on the preset.

To save all the presets to the disk, select "Save All Presets to Disk".

# Other Details
## Scale
On the very top you can select the scale of the program window. Use this if the window is either too small or large.
