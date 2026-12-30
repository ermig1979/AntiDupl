# Regression tests

Every folder in [`Cases`](Cases) holds a few small images and a `case.txt`, which says which of them are copies of each other. The tests search each folder with every algorithm and fail when AntiDupl finds something else.

## Run them

Build the solution (Release, x64), then:

```
dotnet test bin\Release\tests\AntiDupl.NET.Regression.Tests.dll
```

One case only: add `--filter DisplayName~turned-copies`. In Visual Studio they are in the Test Explorer. GitHub runs them for every pull request.

## Add a case

1. Make a folder in `Cases` and put the images in: small ones, made for this or free to share.
2. Run the tests. The new case fails and prints lines for its `case.txt`.
3. Copy the lines that are right into `case.txt`, correct the others.

There is no list to add it to and nothing to build again, so branches can bring their own cases without getting in each other's way.

## case.txt

```
# A comment: what this case is for.
option transformedImage = true

picture.png | copy.jpg | small.jpg : SSIM 0.5, Butteraugli 6
picture.png | turned.jpg : Turn_90
picture.png | edited.png : SSIM 0.5-2, Butteraugli no
picture.png | other.png : no
```

A line names two or more files, and after the colon what is expected of every pair of them:

| Expected | Meaning |
| --- | --- |
| `SSIM 0.5` | SSIM finds the pair, with a difference of at most 0.5 |
| `SSIM 0.5-2` | ... with a difference from 0.5 to 2 |
| `SSIM no` | SSIM doesn't find it |
| `identical` | found with a difference of 0 |
| `not identical` | not found with a difference of 0 |
| `no` | not found |
| `Turn_90`, `MirrorTurn_0`, ... | the transform that makes the second file of the first |

* The algorithms are `SquaredSum`, `SSIM`, `LocalColor`, `Butteraugli` and `ButteraugliAligned`, each with the program's default threshold. The last four rows of the table hold for every algorithm, or for one: `LocalColor identical`.
* What a line doesn't mention isn't checked, but a pair that is found and is in no line fails the test.
* `option` sets any option of the core by its name in `CoreCompareOptions`, `CoreSearchOptions`, `CoreAdvancedOptions` or `CoreDefectOptions`.
* `known issue: <what, or a link>` is for a bug that isn't fixed yet: the case is skipped instead of failing. The branch that fixes it deletes the line.
