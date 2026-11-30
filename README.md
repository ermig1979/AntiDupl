![AntiDupl screenshot](https://ermig1979.github.io/AntiDupl/data/help/english/files/MainForm.png)

Typically, modern computer users have large collections of images in various formats. 
With more of these collections, it is more likely to have a large number of duplicates. 
The natural desire of the user is to get rid of them. However, if the collection is large 
enough, performing this manually is a very tedious and unproductive task. AntiDupl.NET is a
program to help you automate this process. It can find and display duplicate images in the 
most common graphic formats: JPEG, GIF, TIFF, BMP, PNG, EMF, WMF, WEBP, EXIF, ICON, JP2, PSD,
DDS, HEIF, HEIC, TGA, AVIF and JXL. 
The comparison is based on the contents of the files, so the program can find not only 
almost identical, but also similar images. In addition, the program can find images with some 
types of defects.

[AntiDupl.NET](https://ermig1979.github.io/AntiDupl) is free and open-source software. 
It is simple to use, has high speed and accuracy of work, and supports Russian and English interfaces.

## Photo group comparison (WinForms)

Choose **View → View mode of results → Compare groups** to review a group one image at a time. The reference is on top and the current comparison is below it. The scrollable strip between the previews and the results table shows the other images in the group. Select a thumbnail to change the comparison, or choose **Select as reference** to swap the two previews. Zoom and pan are synchronized. Double-click a photo to open it in the default viewer.

The group controls are in the main toolbar. Use **List** to show or hide the original duplicate table on the right, and click a pair in the table to open it in the comparison. The hand icon marks the current pair as **Not a duplicate**. Use the original delete buttons for either image, or mark multiple photos and send them to the Recycle Bin together. Classic searches show direct matches together. A chain of matches alone does not put all of its images in one group.

### DINOv2 search

Select **DINOv2** in the main toolbar's algorithm dropdown and use the normal **Start** button. The adjacent percentage is the maximum distance between image embeddings. It defaults to **45%** and can be set in whole percentage points. Lower values are stricter. DINOv2 uses a separate threshold from the classic algorithms. Its results appear in the group view and in either pair-table view. Rename and in-app undo are currently available for classic results only.

The WinForms build needs the matching **AntiDupl.dll 2.4.0** for DINOv2 search. The portable ZIP does not include the model weights. To set up the models:

1. Download the [DINOv2 Base ONNX model](https://huggingface.co/onnx-community/dinov2-base/resolve/89031da/onnx/model.onnx) and place it next to the executable as `models/dinov2-base.onnx`.
2. To verify matches geometrically, enable **SuperPoint + LightGlue** under **Search → Options → Compare**. AntiDupl can download the [LightGlue ONNX model](https://github.com/fabio-sim/LightGlue-ONNX/releases/tag/v2.0) automatically when it is enabled, or you can place `superpoint_lightglue_pipeline.onnx` in the same `models` folder.

You can set custom model paths under **Search → Options → Compare**. The search falls back to the CPU if CUDA is unavailable.

Building AntiDupl.NET
=====================
1. Download Visual Studio 2022
e.g. the Community Edition:

	https://visualstudio.microsoft.com/vs/community/
	
2. In the Visual Studio Installer select following workloads
- .NET Desktop development
- Desktop development with C++
Info: Current latest default toolset is v143
3. Download [vcpkg](https://github.com/Microsoft/vcpkg) dependency manager,
e.g. by using git:
```
	git clone https://github.com/Microsoft/vcpkg.git
```
4. Install [vcpkg](https://github.com/Microsoft/vcpkg):
```
	cd vcpkg
	./bootstrap-vcpkg.bat
	./vcpkg integrate install
```
5. Open Visual solution file
```
	src\AntiDupl.sln
```
6. Start building AntiDupl.NET in Visual Studio.
Depended libraries will be automatically loaded and built by vcpkg.

Command line tool AntiDuplX
===========================
There is a command line tool [AntiDuplX](https://github.com/ermig1979/AntiDuplX) to search for similar and damaged images. 
This is a standalone project which uses a similar algorithm for image comparison. It works on Linux and Windows.
