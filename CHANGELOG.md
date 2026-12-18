## [2.0.2] - 2026-12-13

### Fixed
- Fixed `Layout` 'Align Content' set to 'Center' resulting in incorrect cross-axis positions with uneven padding along the corresponding axes

## [2.0.1] - 2026-12-12

### Added
- Added public setters for all `ILayoutElement` properties in `LayoutItem` (except for `preferredWidth/Height` and `layoutPriority`, since these are unused)

### Changed
- `LayoutItem.maxWdith/Height` can now be get/set even in Unity versions below 6.6 (though the `ILayoutElement` interface only includes them in 6.6+)

### Fixed
- Fixed `Layout` not checking `ILayoutIgnorer.ignoreLayout` property (`LayoutItem` now only uses the interface property instead of its own public prop)
- Fixed grow sizing not working for a `LayoutItem` that has a `Layout` parent and `ignoreLayout = true`
- Fixed remaining space not being redistributed to other grow children when a grow item doesn't fill its available space due to maxWidth/Height

## [2.0.0] - 2026-12-06

uLayout is now in a state that I consider to be mostly feature-complete, with no major outstanding bugs (that I know of). I'll be taking a break from updates for the forseeable future, though I'm happy to keep fielding pull requests if anyone wants to add a new feature, or finds/fixes a bug!

### Added
- Added an explanation of the uGUI execution order to the README
- Added tooltips for various uLayout component properties

### Fixed
- Fixed wrapped lines/columns not updating after a parent resize in certain cases
- Fixed wrapped lines/columns being positioned incorrectly & overlapping in certain cases

### Changed
- `LayoutText` now requires a `TextMeshProUGUI` rather than the abstract `TMP_Text`
- Generally cleaned up the `Layout` code to be easier to read & understand
  - A growing `Layout` now explicitly runs its sizing pass *after* being grown (for each grow axis)

## [1.8.3] - 2026-12-01

### Fixed
- Fixed plain uGUI elements added via `GameObject > UI (Canvas) > ...` having a position of (0, 0) after the first layout pass (editor-only)
- `Layout` skips line packing if all children are disabled/ignored
- Fixed wrapped `Layout` adding an empty line with an out of range start/end index in some cases
- Fixed wrapped `Layout` breaking lines with an inner-spacing gap, instead of flush with the last child
- Fixed `Layout` vertical pass running multiple times in some cases
- @fabianboth - Fixed more cases of checking `UseMaxWidth` instead of `UseMinWidth`

### Known Issues
- Wrapping children inside of nested layouts fail to wrap in certain cases
- Wrapping children inside of nested layouts are sometimes positioned incorrectly during the initial layout pass

## [1.8.2] - 2026-11-03

### Added
- Added a menu item for quickly adding a `LayoutItem` with an `Image` component attached (`GameObject > UI (Canvas) > LayoutItem (+ Image)`)
- Added a special check in `Layout` for a child added with `GameObject > Create Empty`, which triggers `OnTransformChildrenChanged()` *before* Unity replaces its `Transform` component with a `RectTransform`

### Fixed
- Reverted unintended change from v1.8.0: on a `Layout` with no children, setting an axis to FitContent will shrink to zero (plus any padding).
  - This is intended behavior &mdash; to prevent an item from fully shrinking, use the `MinWdith` and `MinHeight` parameters (along with `UseMinWidth` and `UseMaxWidth`)
- Various fixes & improvements to `Layout` behavior when working with plain `RectTransform` children
- Fixed `Layout` checking `UseMaxWidth` instead of `UseMinWidth` during a wrapped grow pass
- Fixed `LayoutText` with y sizing set to FitContent having a height of 0 on the first layout rebuild after being enabled
  - `LayoutText` now calculates its preferred size immediately on enable 
- @fabianboth - Fixed `LayoutText` using outdated vertical size info

### Changed
- Moved editor scripts into `Poke.UI.Editor` namespace
- A `LayoutItem` no `Layout` parent, with sizing set to grow, will stretch to fit using its anchors, rather than setting its size directly
- `Layout` will skip the positioning pass if it has no children
- `LayoutText` overrides `TMP_Text.textWrappingMode` when x sizing is set to FitContent
  - `TextWrappingModes.Normal` when `UseMaxWidth` is set to true
  - `TextWrappingModes.None` when false

### Removed
- Removed the 'Ignore Child Scale' parameter &mdash; child scale is now always ignored. There appears to be a bug with `Transform.localScale` reporting incorrect values on the frame it is created

### Known Issues
- Adding a plain uGUI (`Image`, `Toggle`, `Slider`, etc) child using `GameObject > UI (Canvas) > ...` results in an anchored position of (0, 0) after the initial layout, despite the attached `RectTransform` reading the correct size.
  - I've dug through the internals of how these menu options instantiate their respective objects, yet have been unable to replicate the behavior programmatically &mdash; it seems to be an unavoidable problem with uGUI's internal logic for creating new objects in the editor.
  - Subsequent layout passes will position the item correctly (so you can just toggle the item off and on quickly). This also means there should be no issues at runtime.
  - If it really bothers you, the issue can be avoided entirely by manually creating an object, then adding uGUI components.

## [1.8.1] - 2026-10-22

### Added
- Added a public setter for `LayoutItem.Sizing`

### Fixed
- Fixed grow sizing logic when parent is not a `Layout`

## [1.8.0] - 2026-10-18

### Added
- Added a basic fps/frametime display on the demo scene

### Fixed
- @fabianboth - Fixed `LayoutItem` setting driven `RectTransform` properties incorrectly in specific cases

### Changed
- `LayoutItem`, `Layout` and `LayoutText` are now fully event-driven, and no longer poll for changes in properties, children, text contents, etc. This means there is zero runtime cost when nothing in the layout is changing :D
  - shoutout to @fabianboth for getting things started
- `LayoutText` now inherits from `UnityEngine.UI.ILayoutSelfController` as a workaround for receiving layout events even when there is no `Layout` parent
- `LayoutItem` now inherits from `UnityEngine.UI.ILayoutIgnorer` for posterity
- Disabled logging in release builds

### Removed
- Removed the 'Refresh Child Cache' button from the `Layout` custom inspector, as it is (theoretically) no longer needed &mdash; every enable/disable of a `LayoutItem` queues a cache refresh in a parent `Layout`

## [1.7.2] - 2026-09-25

### Fixed
- Added `ILayoutElement` max width/height properties in Unity 6.6+ - shoutout @IbrahimOezhan
- Fixed layout being dirtied by ignored child resizing - shoutout @MStankovic114

## [1.7.1] - 2026-08-07

### Fixed
- Fixed canvas null reference in `LayoutItem` OnDrawGizmosSelected()
- `LayoutItem` forces parent cache refresh on enable (if parent is `Layout`)
- `Layout` sets parent dirty prior to layout change
- `Layout` cache refresh sets itself and parent dirty

## [1.7.0] - 2026-08-06

### Added
- `Layout`
  - Added `Overflow Wrap` parameter!
    - Should behave very similar to `flex-wrap` CSS property, where overflowing items are automatically moved to a new line/column
    - Works with all layout directions, justify/align-content combos, as well as `FitContent` and `Grow` SizingModes
    - shoutout to @BeytullahKalay for getting things started
  - Added `Line Spacing` parameter for use in conjunction with wrap
  - Added `Align Items` parameter to control the cross-axis alignment of elements within their respective lines
- Integrated public properties for `UnityEngine.UI.ILayoutElement` in `LayoutItem`: min/preferred/flexible width/height, which were previously unused
  - "preferred" properties return uLayout's max width/height values
  - In theory this means better compatibility with uGUI's built-in layout components, but also I haven't tested lol

### Changed
- Fully redesigned custom editors for `LayoutItem`, `Layout`, and `LayoutText` using UI Toolkit -- should be much more intuitive to work with :)
  - Unity versions prior to 6000.0 will fallback to IMGUI editors -- submit an issue if you encounter any bugs or parity issues!
- `AlignContent` no longer controls the in-line, cross-axis position of individual items, rather positioning lines/columns as a whole (see `Align Items` for more)

### Fixed
- Added missing package dependency for `com.unity.ugui` (shoutout @j-tucc)

## [1.6.4] - 2026-06-26

### Added
- Added `OnLayoutChanged` event to `Layout`, which is useful for waiting for the layout to complete before showing procedural content

### Changed
- Extra detail in `Layout` logging

## [1.6.3] - 2026-05-19

### Added
- Added public properties for `Layout` fields (padding, direction, justify/align content, etc) - shoutout @IbrahimOezhan

### Fixed
- Visual state is properly updated when editing multiple objects at once

## [1.6.2] - 2026-04-04

### Fixed
- Added RectTransform null checks in `Layout` (RefreshChildCache and CheckIgnoreElem) - shoutout @realkotob

## [1.6.1] - 2026-03-10

### Fixed
- Fixed `LayoutText` not working when it has no `Layout` parent
- Fixed `Layout` driving pivot of non-`LayoutItem` children

## [1.6.0] - 2026-03-09

### Changed
- Rewrote all uLayout components to implement Unity's ILayoutElement and ILayoutController interfaces to receive native canvas layout events
  - Massive stability improvement, especially using grow sizing. It's basically perfect now.
  - Massive editor responsiveness improvement. Again, basically perfect.
  - Small performance improvement over the previous method all-around
  - `LayoutRoot` component is no longer needed, meaning no special edge cases need to be handled for prefab editing
- `Layout` no longer controls child pivot point, and can handle child objects with any pivot
- Improved logging some more

### Removed
- Removed `LayoutRoot`.

## [1.5.5] - 2026-03-06

### Fixed
- Fixed grow sizing not respecting ignored/disabled children
- Improved logging
- Slightly improved `LayoutText` grow performance

## [1.5.4] - 2026-03-05

### Fixed
- Partially rewrote grow sizing algorithm to be more stable & ensure correct order
- Improved `LayoutText` grow sizing behavior (again)
  - Fixed text container not resizing if text has to change shape in response to grow width
- FINALLY fixed Layouts looking completely wrong for one frame after being enabled for the first time (as far as I can tell)

## [1.5.3] - 2026-03-04

### Changed
- `Layout` takes into account child transform scale when calculating fit size (this can be disabled if you want to ignore child scale)

### Fixed
- Improved `LayoutText` grow sizing behavior
- Improved `LayoutText` response to SerializedProperty changes in the editor

### Removed
- Removed `LayoutText` 'maxFontSize' property

## [1.5.2] - 2026-02-09

### Fixed
- Improved accuracy of RectTransform DrivenTransformProperties
  - each RectTransform is now driven by at most one component
  - DrivenTransformProperties are now applied to non-`LayoutItem` objects when appropriate
- Improved `Layout` detection of added/deleted non-`LayoutItem` children
- fixed `LayoutText` regression in 1.5.1

## [1.5.1] - 2026-02-02

### Fixed
- Fixed grow pass running bottom-up instead of top-down
- Queue `LayoutRoot` update on enable
- Fixed TextMeshPro vertices not being updated when resizing `LayoutText`

## [1.5.0] - 2026-01-21

### Added
- Added logging options for `LayoutRoot` and `Layout`

### Changed
- Moved GameObject create methods into "GameObject/UI (Canvas)/Layout/" in Unity 6.3 and above
  - (previous versions use "GameObject/UI/Layout/")

### Fixed
- Fixed `LayoutText` calculating incorrect sizes on enable
- Fixed TextMeshPro not always updating mesh positions when text content changes
- Fixed 'SpaceBetween' `SizingMode` not working with grow children
- 'ignoreLayout' field is now correctly populated in `ChildInfo` on child cache refresh (shoutout @immafirin07)
- Small performance improvements & reduced allocations in `Layout` (shoutout @artyom-zuev)
- Fixed no `LayoutRoot` being present when editing prefabs in-context (shoutout @artyom-zuev)
- Improved `Layout` detection of changes in children
  - Can now detect child index changing
- Fixed occasional NullReferenceExceptions from custom editors (shoutout @artyom-zuev)

## [1.4.2] - 2025-12-20

### Fixed
- check if `Layout` has parent rect (for prefab editing)
  - in prefab editing, the Grow `SizingMode` for any top-level `Layout` objects will act as if it is set to Fixed. 
- fixed `Layout` not finding `LayoutRoot` on same object if parent is null

## [1.4.1] - 2025-12-17

### Fixed
- refresh `Layout` on enable

## [1.4.0] - 2025-12-17

### Changed
- HUGE (9-10x) performance improvements
  - demo scene went from ~21ms &rarr; 2.1ms (in editor) on my machine
- Layout updates are now only triggered when an element resizes
  - `LayoutRoot` also only refreshes `Layout` objects whose children actually changed
- Greatly reduced number of `Layout` child cache refreshes
- `LayoutText` objects now only resize on TMP render events (which are only called when text content/size changes)
- `Layout` inner spacing field is now ignored when using JustifyContent: SpaceBetween
  - The field is also greyed out in the inspector :)

### Removed
- removed `LayoutRoot` tickrate field

## [1.3.2] - 2025-12-15

### Fixed
- fixed Editor asmdef

## [1.3.1] - 2025-12-15

### Fixed
- fixed UPM sample import

### Changed
- asmdef changes

## [1.3] - 2025-12-15

### Changed
- converted to UPM package format

## [1.2.4] - 2025-12-13

### Removed
- removed unused transform fields on LayoutItem

## [1.2.3] - 2025-12-12

### Fixed
- fixed SpaceBetween issues
- LayoutText GameObject create function sets text alignment to capline

### Changed
- switched to MIT license

## [1.2.2] - 2025-12-7

### Added
- added uLayout items to editor GameObject/right-click menu

## [1.2.1] - 2025-12-7

### Fixed
- switched to unscaled time for layout system tick

## [1.2] - 2025-12-6

### Added
- added flex-grow functionality!
- added `LayoutItem` icon and removed the `IgnoreLayout` one

### Changed
- renamed `SizingMode` options (now FitContent, Fixed, Grow)
- renamed `IgnoreLayout` to `LayoutItem`, which is a parent class for `Layout` and `LayoutText`. It implements the sizing half of the system, and can be used instead of `Layout` if you don't need the child positioning logic.
- replaced Debug.Draw calls with Gizmos.Draw for consistent scene-view gizmos
- improved inspector GUI for `LayoutItem` and `Layout`