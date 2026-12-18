/*
    Copyright (c) 2026 Alex Howe

    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to deal
    in the Software without restriction, including without limitation the rights
    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:

    The above copyright notice and this permission notice shall be included in all
    copies or substantial portions of the Software.
*/
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Poke.UI
{
    [ExecuteAlways]
    public class Layout : LayoutItem, ILayoutGroup
    {
        public event Action OnLayoutChanged;
        
        [Tooltip("How much space to add between each rect edge and the Layout children")]
        [SerializeField] private Margins            m_padding;
        [Tooltip("Sets the direction for the Layout's primary axis: horizontal for Row/RowReverse, vertical for Column/ColumnReverse")]
        [SerializeField] private LayoutDirection    m_direction;
        [Tooltip("How the Layout should position its children along the primary axis")]
        [SerializeField] private Justification      m_justifyContent;
        [Tooltip(
            "How the Layout should position its children, *as a block*, along the cross axis. To " +
            "position children within their respective rows/columns, see \"Align Items\""
        )]
        [SerializeField] private Alignment          m_alignContent;
        [Tooltip("How much space to add between each child in the layout, along the primary axis")]
        [SerializeField] private float              m_innerSpacing;
        [Tooltip("Should the Layout wrap children that extent past the rect edges onto new rows/columns?")]
        [SerializeField] private bool               m_wrap;
        [Tooltip("How much space to add between each row/column, along the cross axis")]
        [SerializeField] private float              m_lineSpacing;
        [Tooltip("How the layout should position its children *within their respective rows/columns* along the cross axis")]
        [SerializeField] private Alignment          m_alignItems;

        #region Properties
        public Margins Padding
        {
            get => m_padding;
            set
            {
                m_padding = value;
                SetDirty();
            }
        }
        public LayoutDirection Direction
        {
            get => m_direction;
            set
            {
                m_direction = value;
                SetDirty();
            }
        }
        public Justification JustifyContent
        {
            get => m_justifyContent;
            set
            {
                m_justifyContent = value;
                SetDirty();
            }
        }
        public Alignment AlignContent
        {
            get => m_alignContent;
            set
            {
                m_alignContent = value;
                SetDirty();
            }
        }
        public float InnerSpacing
        {
            get => m_innerSpacing;
            set
            {
                m_innerSpacing = value;
                SetDirty();
            }
        }
        public bool Wrap
        {
            get => m_wrap;
            set
            {
                m_wrap = value;
                SetDirty();
            }
        }
        public float LineSpacing
        {
            get => m_lineSpacing;
            set
            {
                m_lineSpacing = value;
                SetDirty();
            }
        }
        public Alignment AlignItems {
            get => m_alignItems;
            set {
                m_alignItems = value;
                SetDirty();
            }
        }
        #endregion

        public int ChildCount => _children.Count;
        public Vector2Int GrowChildCount => _growChildCount;
        
        public LayoutDirection Direction {
            get => m_direction;
            
            set {
                m_direction = value;
                SetDirty();
            }
        }
        
        public Justification JustifyContent {
            get => m_justifyContent;
            
            set {
                m_justifyContent = value;
                SetDirty();
            }
        }
        
        public Alignment AlignContent {
            get => m_alignContent;
            
            set {
                m_alignContent = value;
                SetDirty();
            }
        }

        public float InnerSpacing {
            get => m_innerSpacing;
            
            set {
                m_innerSpacing = value;
                SetDirty();
            }
        }
        

        protected override bool FitOwnContent => true;
        protected override string LogPrefix => "L";

        private readonly List<ChildInfo>    _children = new();
        private Vector2                     _contentSize;
        private Vector2Int                  _growChildCount;
        private int                         _ignoreCount;
        private Vector2                     _innerSize;
        private bool                        _isRowDirection;
        private readonly List<LineInfo>     _lines = new();
        private bool                        _precalcYSize;
        private bool                        _refreshCache;
        private bool                        _refreshedHrz, _refreshedVrt;
        private bool                        _wrapColumns;
        
        #region TypeDef
        public enum Justification
        {
            Start,
            Center,
            End,
            SpaceBetween
        }

        public enum Alignment
        {
            Start,
            Center,
            End
        }

        public enum LayoutDirection
        {
            Row,
            Column,
            RowReverse,
            ColumnReverse
        }

        private class ChildInfo
        {
            public int index;
            public GameObject gameObject;
            public RectTransform rect;
            public LayoutItem li;
            public ILayoutIgnorer ignorer;
            public Vector2 size;
            public Margins margins;
            public bool ignore;
            public int lineIndex;
        }

        private struct LineInfo
        {
            public int firstItemIdx;      // first child index in _children for this line (inclusive)
            public int lastItemIdx;       // last child index in _children for this line (inclusive)
            public int itemCount;
            public int ignoreCount;
            public float primarySize;      // sum of non-grow primary sizes + innerSpacing * (count-1)
            public float crossSize;        // max cross size of the line
        }
        #endregion

        #region Layout MonoBehavior
        protected override void OnDrawGizmosSelected() {
            base.OnDrawGizmosSelected();

            Matrix4x4 ltw = _rect.localToWorldMatrix;

            if(m_padding.top != 0 || m_padding.bottom != 0 || m_padding.left != 0 || m_padding.right != 0) {
                Rect r = new Rect(_rectCorners[0], _rectCorners[2] - _rectCorners[0]);
                r.position += (Vector2)(ltw * new Vector2(m_padding.left, m_padding.bottom));
                r.size -= (Vector2)(ltw * new Vector2(m_padding.left + m_padding.right, m_padding.top + m_padding.bottom));

                LayoutUtil.DrawDebugBox(r, _rect.position.z, Color.green);
            }
        }
        
        protected override void OnEnable() {
            base.OnEnable();
            _rect.sendChildDimensionsChange = true;
            QueueCacheRefresh();
        }

        // react if any children were added/removed, or if their order changed
        private void OnTransformChildrenChanged() {
            Log("<color=cyan>children changed</color>");
            QueueCacheRefresh();
        }

        // react if rect changes size (excluding during a layout rebuild)
        protected override void OnRectTransformDimensionsChange() {
            // for some reason this event is still invoked even if the object is disabled
            if(isActiveAndEnabled && !CanvasUpdateRegistry.IsRebuildingLayout()) {
                Log("<color=cyan>rect size changed</color>");
                SetDirty();
            }
        }
        
        // react if child rect changes size (excluding during a layout rebuild)
        private void OnChildRectTransformDimensionsChange() {
            if(!CanvasUpdateRegistry.IsRebuildingLayout()) {
                Log("<color=cyan>child changed size</color>");
                SetDirty();
            }
        }
        #endregion

        protected override void PreLayout() {
            base.PreLayout();
            _refreshedHrz = false;
            _refreshedVrt = false;
        }
        
        #region ILayoutGroup - Horizontal Layout
        public override void CalculateLayoutInputHorizontal() {
            if(_refreshedHrz) return;
            // Layout setup stuff, since CalculateLayoutInputHorizontal always runs first
            if(_refreshCache) {
                RefreshChildCache();
                _refreshCache = false;
            }
            _isRowDirection = m_direction == LayoutDirection.Row || m_direction == LayoutDirection.RowReverse;
            _wrapColumns = m_wrap && !_isRowDirection;

            _contentSize = Vector2.zero;
            _lines.Clear();
            
            base.CalculateLayoutInputHorizontal();
            
            ReadChildren();
            
            // if sizing is set to grow, the final rect size is unknown until after the parent has been sized
            // in that case, the sizing pass is deferred until after the rect is grown
            if(m_sizing.x == SizingMode.Grow) {
                Log("deferring horizontal sizing until grow pass");
            }
            else if(_wrapColumns) {
                Log("vertical wrap - deferring horizontal sizing until after vertical pass");
            }
            // normal horizontal sizing pass
            else {
                _contentSize.x = GetContentWidth();
                if(m_sizing.x == SizingMode.FitContent) ApplyFitSizingX(_contentSize.x);
                _innerSize.x = _rect.rect.size.x - m_padding.left - m_padding.right;

                if(m_wrap && _contentSize.x > _innerSize.x && _ignoreCount < _children.Count) {
                    _contentSize = PackLines();
                    if(m_sizing.x == SizingMode.FitContent) ApplyFitSizingX(_contentSize.x);
                }
            }
        }
        
        public void SetLayoutHorizontal() {
            if(_refreshedHrz || _children.Count == 0) return;
            Log("<color=green>SetLayoutHorizontal</color>");
            
            // horizontal wrap
            if(m_wrap && _isRowDirection && _lines.Count > 0) {
                GrowChildrenHorizontal(_innerSize.x, _contentSize.x);
                foreach(LineInfo line in _lines) {
                    HorizontalLayout(line.firstItemIdx, line.lastItemIdx, line.crossSize, line.primarySize, line.ignoreCount);
                }
            }
            // vertical wrap - defer horizontal layout
            // vertical wrap requires calculating vertical sizes BEFORE horizontal layout
            else if(m_wrap && _lines.Count > 0 && !_isRowDirection) {
                Log("vertical wrap enabled - deferring horizontal layout");
            }
            // no wrap
            else {
                GrowChildrenHorizontal(_innerSize.x, _contentSize.x);
                HorizontalLayout(0, _children.Count-1, _contentSize.x, _contentSize.x, _ignoreCount);
            }

            _refreshedHrz = true;
        }
        #endregion

        #region ILayoutGroup - Vertical Layout
        public override void CalculateLayoutInputVertical() {
            base.CalculateLayoutInputVertical();
            if(_refreshedVrt) return;
            
            ReadChildren();
            
            // if sizing is set to grow, the final rect size is unknown until after the parent has been sized
            if(m_sizing.y == SizingMode.Grow) {
                Log("deferring vertical sizing until grow pass");
            }
            else {
                _contentSize.y = GetContentHeight();
                if(m_sizing.y == SizingMode.FitContent) ApplyFitSizingY(_contentSize.y);
                _innerSize.y = _rect.rect.size.y - m_padding.top - m_padding.bottom;

                
                if(m_wrap && !_isRowDirection && _contentSize.y > _innerSize.y && _ignoreCount < _children.Count) {
                    _contentSize = PackColumns();
                    if(m_sizing.y == SizingMode.FitContent) ApplyFitSizingY(_contentSize.y);
                    if(m_sizing.x == SizingMode.FitContent) ApplyFitSizingX(_contentSize.x);
                }

                if(_wrapColumns) _innerSize.x = _rect.rect.size.x - m_padding.left - m_padding.bottom;
            }
        }

        public void SetLayoutVertical() {
            if(_refreshedVrt || _children.Count == 0) return;
            Log("<color=green>SetLayoutVertical</color>");
            
            GrowChildrenVertical(_innerSize.y, _contentSize.y);
            
            if(m_wrap && _lines.Count > 0) {
                // horizontal wrap
                if(_isRowDirection) {
                    float offset = 0;
                    foreach(LineInfo line in _lines) {
                        VerticalLayout(line.firstItemIdx, line.lastItemIdx, line.crossSize, _contentSize.y, line.ignoreCount, offset);
                        offset += line.crossSize + m_lineSpacing;
                    }
                }
                // vertical wrap
                else {
                    foreach(LineInfo line in _lines) {
                        VerticalLayout(line.firstItemIdx, line.lastItemIdx, line.crossSize, line.primarySize, line.ignoreCount);
                    }
                    
                    GrowChildrenHorizontal(_innerSize.x, _contentSize.x);
                    
                    float offset = 0;
                    foreach(LineInfo line in _lines) {
                        HorizontalLayout(line.firstItemIdx, line.lastItemIdx, line.crossSize, _contentSize.x, line.ignoreCount, offset);
                        offset += line.crossSize + m_lineSpacing;
                    }
                }
            }
            // no wrap
            else {
                VerticalLayout(0, _children.Count-1, _contentSize.y, _contentSize.y, _ignoreCount);
            }

            OnLayoutChanged?.Invoke();
            _refreshedVrt = true;
        }
        #endregion

        #region Layout Helpers
        private void ReadChildren() {
            Log("<color=white>Reading child info</color>");
            _ignoreCount = 0;
            _growChildCount = Vector2Int.zero;
            foreach(ChildInfo c in _children) {
                ReadChild(c);
                if(c.ignore) {
                    _ignoreCount++;
                }
                if(c.li && c.li.Sizing.x == SizingMode.Grow) _growChildCount.x++;
                if(c.li && c.li.Sizing.y == SizingMode.Grow) _growChildCount.y++;
            }
        }
        
        private void ReadChild(ChildInfo c) {
            if(!c.rect) {
                // workaround for empty gameobject being added without RectTransform
                Debug.LogWarning(
                    $"[{Time.frameCount}] [L:{name}]: child \"{c.gameObject.name}\" is missing RectTransform - checking if one was added"
                );
                c.rect = c.gameObject.GetComponent<RectTransform>();
                if(c.rect) Log("found rect");
            }
            
            c.ignore = c.rect == null || !c.gameObject.activeSelf || (c.ignorer != null && c.ignorer.ignoreLayout);
            
#if UNITY_EDITOR
            // set driven properties for non-LayoutItem children
            if(!c.li && c.rect && !c.ignore) {
                Log($"setting driven position & anchors for child \"{c.gameObject.name}\"");
                _tracker.Add(
                    this,
                    c.rect,
                    DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.Anchors
                );
            }
#endif
            
            c.margins = c.li ? c.li.Margins : default;
            c.size = c.rect ? c.rect.rect.size : Vector2.zero;
            
            Log($"read child \"{c.gameObject.name}\" - size: {c.size}, margins: {c.margins}");
        }
        
        private void RefreshChildCache() {
            _children.Clear();
            _lines.Clear();
            
            int childCount = transform.childCount;
            Log($"<color=white>Refreshing child cache</color> - {childCount} children detected");

            for(int i = 0; i < childCount; i++) {
                GameObject g = transform.GetChild(i).gameObject;
                RectTransform rt = g.GetComponent<RectTransform>();
                LayoutItem li = g.GetComponent<LayoutItem>();
                
                ChildInfo c = new ChildInfo {
                    index = i,
                    gameObject = g,
                    rect = rt,
                    li = li,
                    ignorer = li ? li : g.GetComponent<ILayoutIgnorer>(),
                    margins = li ? li.Margins : default,
                    size = rt ? rt.rect.size : Vector2.zero
                };
                
                Log($"Adding child \"{c.gameObject.name}\" - size: {c.size}, layoutitem: {li != null}, ignore: {c.ignore}");
                
                _children.Add(c);
            }

#if UNITY_EDITOR
            // Special editor-only case to handle adding plain uGUI components (Image, Toggle, Slider, etc) via the GameObject menu.
            // For some reason these objects have some sort of delayed instantiation, which results in them being positioned at (0, 0),
            // despite their RectTransform components having the correct size and everything... very, very strange.
            // Also, the behavior is impossible to replicate using custom instantiation (new GameObject(), ObjectFactory.CreateGameObject(),
            // DefaultControls.CreateImage) -- these all result in a correct layout position.
            // It's a bit of a bandaid fix, but I think the added pass is worth it to give users the sense that everything Just Works(tm)
            foreach(ChildInfo c in _children) {
                if(!c.li && c.gameObject.activeSelf) {
                    StartCoroutine(DelayedMultiPass());
                    break;
                }
            }
#endif
        }

#if UNITY_EDITOR
        // see comment above ^^^
        private IEnumerator DelayedMultiPass() {
            yield return null;
            Log("<color=cyan>Editor Deferred Pass</color>");
            SetDirty();
        }
#endif
        
        private void SetAnchorX(RectTransform rt, float x) {
            rt.anchorMin = rt.anchorMin.SetX(x);
            rt.anchorMax = rt.anchorMax.SetX(x);
        }
        
        private void SetAnchorY(RectTransform rt, float y) {
            rt.anchorMin = rt.anchorMin.SetY(y);
            rt.anchorMax = rt.anchorMax.SetY(y);
        }
        #endregion
        
        #region LayoutItem overrides
        internal override float GrowHorizontal(bool hasParent, float space = 0) {
            float rectWidth = base.GrowHorizontal(hasParent, space);

            _contentSize.x = GetContentWidth();
            _innerSize.x = rectWidth - m_padding.left - m_padding.right;
            if(m_wrap && _isRowDirection && _contentSize.x > _innerSize.x && _ignoreCount < _children.Count) {
                _contentSize = PackLines();
            }
            
            return rectWidth;
        }

        internal override float GrowVertical(bool hasParent, float space = 0) {
            float rectHeight = base.GrowVertical(hasParent, space);
            
            _contentSize.y = GetContentHeight();
            _innerSize.y = rectHeight - m_padding.top - m_padding.bottom;
            if(m_wrap && !_isRowDirection && _contentSize.y > _innerSize.y && _ignoreCount < _children.Count) {
                _contentSize = PackColumns();
            }

            return rectHeight;
        }
        #endregion
        
        #region Layout Internal
        private float GetContentWidth() {
            Log("<color=white>Calculating horizontal content size</color>");
            if(_children.Count > 0) {
                // normal non-wrap sizing
                if(_lines.Count == 0) {
                    float primarySize = m_justifyContent == Justification.SpaceBetween ? 0 : m_innerSpacing * Mathf.Max(0, _children.Count - _ignoreCount - 1);
                    float crossSize = 0;

                    // calculate content size
                    float maxCrossSize = 0;
                    foreach(ChildInfo c in _children) {
                        // skip disabled/ignore items
                        if(c.ignore)
                            continue;
                        
                        bool grow = c.li && c.li.Sizing.x == SizingMode.Grow;
                        float margins = c.margins.left + c.margins.right;
                        
                        if(_isRowDirection)
                            primarySize += grow ? 0 : c.size.x + margins;
                        else
                            maxCrossSize = Mathf.Max(maxCrossSize, grow ? 0 : c.size.x + margins);
                    }
                    crossSize += maxCrossSize;

                    // save content size for later
                    return _isRowDirection ? primarySize : crossSize;
                }
                // wrap - rows/columns have already been packed, and content size is known
                else {
                    Log("skipping width measurements - already calculated during line/column packing");
                    return _contentSize.x;
                }
            }

            return 0;
        }
        
        private float GetContentHeight() {
            Log("<color=white>Calculating vertical content size</color>");
            if(_children.Count > 0) {
                // normal non-wrap sizing
                if(_lines.Count == 0) {
                    float primarySize = m_justifyContent == Justification.SpaceBetween ? 0 : m_innerSpacing * Mathf.Max(0, _children.Count - _ignoreCount - 1);
                    float crossSize = 0;

                    // calculate content size
                    float maxCrossSize = 0;
                    foreach(ChildInfo c in _children) {
                        // skip disabled/ignore items
                        if(c.ignore)
                            continue;

                        bool grow = c.li && c.li.Sizing.y == SizingMode.Grow;
                        float margins = c.margins.top + c.margins.bottom;
                        
                        if(_isRowDirection)
                            maxCrossSize = Mathf.Max(maxCrossSize, grow ? 0 : c.size.y + margins);
                        else
                            primarySize += grow ? 0 : c.size.y + margins;
                    }
                    crossSize += maxCrossSize;

                    // save content size for later
                    return _isRowDirection ? crossSize : primarySize;
                }
                // wrap - rows/columns have already been packed, and content size is known
                else {
                    Log("skipping height measurements - already calculated during line/column packing");
                    return _contentSize.y;
                }
            }

            return 0;
        }

        private void ApplyFitSizingX(float contentWidth) {
            float size = contentWidth + m_padding.left + m_padding.right;
            if(m_useMaxWidth) size = Mathf.Min(m_maxWidth, size);
            if(m_useMinWidth) size = Mathf.Max(m_minWidth, size);
                    
            Log($"fitting horizontally - {size} ({contentWidth} content + {m_padding.left+m_padding.right} padding)");
                    
            _rect.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal,
                size
            );
        }

        private void ApplyFitSizingY(float contentHeight) {
            float size = contentHeight + m_padding.top + m_padding.bottom;
            if(m_useMaxHeight) size = Mathf.Min(m_maxHeight, size);
            if(m_useMinHeight) size = Mathf.Max(m_minHeight, size);
                    
            Log($"fitting vertically - {size} ({contentHeight} content + {m_padding.top+m_padding.bottom} padding)");
                    
            _rect.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                size
            );
        }
        
        private void HorizontalLayout(int childStartIdx, int childEndIdx, float columnWidth, float contentWidth, int ignoreCount, float startOffset = 0) {
            Log($"content total width: {contentWidth}");
            
            float offset = startOffset;
            float leftover;
            float spacing = 0;
            
            switch(m_direction) {
                // ROW -> PRIMARY AXIS
                case LayoutDirection.Row:
                    switch(m_justifyContent) {
                        case Justification.Start:
                            offset += m_padding.left;
                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;
                                
                                SetAnchorX(c.rect, 0);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.margins.left + pivot;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset);
                                offset += (c.size.x - pivot) + c.margins.right + m_innerSpacing;
                            }
                            break;
                        case Justification.Center:
                            offset -= (contentWidth + m_padding.left + m_padding.right) / 2;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0.5f);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.margins.left + pivot;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset + m_padding.left);
                                offset += (c.size.x - pivot) + c.margins.right + m_innerSpacing;
                            }
                            break;
                        case Justification.End:
                            offset -= m_padding.right + contentWidth;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 1);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.margins.left + pivot;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset);
                                offset += c.size.x - pivot + c.margins.right + m_innerSpacing;
                            }
                            break;
                        case Justification.SpaceBetween:
                            offset += m_padding.left;
                            leftover = _rect.rect.size.x - contentWidth - m_padding.left - m_padding.right;
                            
                            Log($"space-between leftover: {leftover}");
                            
                            int count = childEndIdx - childStartIdx + 1;
                            if(count > 1)
                                spacing = leftover / (count - ignoreCount - 1);

                            Log($"spacing: {spacing}");
                            
                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.margins.left + pivot;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset);
                                offset += c.size.x - pivot + c.margins.right + spacing;
                            }
                            break;
                    }
                    break;
                // ROW-REVERSE -> PRIMARY AXIS
                case LayoutDirection.RowReverse:
                    switch(m_justifyContent) {
                        case Justification.Start:
                            offset += m_padding.left + contentWidth;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset -= c.size.x - pivot + c.margins.right;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset);
                                offset -= pivot + c.margins.left + m_innerSpacing;
                            }
                            break;
                        case Justification.Center:
                            offset = contentWidth/2;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if (c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0.5f);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset -= c.size.x - pivot + c.margins.right;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(offset);
                                offset -= pivot + c.margins.left + m_innerSpacing;
                            }
                            break;
                        case Justification.End:
                            offset += m_padding.right;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 1);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.size.x - pivot + c.margins.right;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(-offset);
                                offset += pivot + c.margins.left + m_innerSpacing;
                            }
                            break;
                        case Justification.SpaceBetween:
                            offset += m_padding.right;
                            leftover = _rect.rect.size.x - contentWidth - m_padding.left - m_padding.right;

                            int count = childEndIdx - childStartIdx + 1;
                            if(count > 1)
                                spacing = leftover / (count - ignoreCount - 1);

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 1);

                                float pivot = c.size.x * c.rect.pivot.x;
                                offset += c.size.x - pivot + c.margins.right;
                                Log($"position child \"{c.gameObject.name}\" at x: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(-offset);
                                offset += pivot + c.margins.left + spacing;
                            }
                            break;
                    }
                    break;
                // COLUMN/COLUMN-REVERSE -> CROSS AXIS
                case LayoutDirection.Column:
                case LayoutDirection.ColumnReverse:
                    switch(m_alignContent) {
                        case Alignment.Start:
                            offset = m_padding.left + startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0);

                                AlignColumnItem(c, offset, columnWidth);
                            }
                            break;
                        case Alignment.Center:
                            offset = m_padding.left/2 - m_padding.right/2 - contentWidth/2 + startOffset;
                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 0.5f);

                                AlignColumnItem(c, offset, columnWidth);
                            }
                            break;
                        case Alignment.End:
                            offset = -m_padding.right - contentWidth + startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorX(c.rect, 1);

                                AlignColumnItem(c, offset, columnWidth);
                            }
                            break;
                    }
                    break;
            }
        }

        private void VerticalLayout(int childStartIdx, int childEndIdx, float lineHeight, float contentHeight, int ignoreCount, float startOffset = 0) {
            Log($"content total height: {contentHeight}");
            
            float offset = 0;
            float leftover;
            float spacing = 0;
            int index = 0;
            switch(m_direction) {
                // ROW/ROW-REVERSE -> CROSS AXIS
                case LayoutDirection.Row:
                case LayoutDirection.RowReverse:
                    switch(m_alignContent) {
                        case Alignment.Start:
                            offset = -m_padding.top - startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 1);

                                AlignRowItem(c, offset, lineHeight);
                            }
                            break;
                        case Alignment.Center:
                            offset = m_padding.bottom/2 - m_padding.top/2 + contentHeight/2 - startOffset;
                            
                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0.5f);

                                AlignRowItem(c, offset, lineHeight);
                            }
                            break;
                        case Alignment.End:
                            offset = m_padding.bottom + contentHeight - startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0);

                                AlignRowItem(c, offset, lineHeight);
                            }
                            break;
                    }
                    break;
                // COLUMN -> PRIMARY AXIS
                case LayoutDirection.Column:
                    switch(m_justifyContent)
                    {
                        case Justification.Start:
                            offset -= m_padding.top;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 1);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset -= c.size.y - pivot + c.margins.top;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset -= pivot + c.margins.bottom + m_innerSpacing;
                            }
                            break;
                        case Justification.Center:
                            offset = contentHeight/2 - startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0.5f);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset -= c.size.y - pivot + c.margins.top;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset -= pivot + c.margins.bottom + m_innerSpacing;
                            }
                            break;
                        case Justification.End:
                            offset = contentHeight - startOffset;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset -= c.size.y - pivot + c.margins.top;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset + m_padding.bottom);
                                offset -= pivot + c.margins.bottom + m_innerSpacing;
                            }
                            break;
                        case Justification.SpaceBetween:
                            offset += m_padding.top;
                            leftover = _rect.rect.size.y - contentHeight - m_padding.top - m_padding.bottom;

                            int count = childEndIdx - childStartIdx + 1;
                            if(count > 1)
                                spacing = leftover / (count - ignoreCount - 1);

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 1);

                                if(index != 0) {
                                    offset += spacing;
                                }

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset += c.size.y - pivot + c.margins.top;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(-offset);
                                offset += pivot + c.margins.bottom;

                                index++;
                            }
                            break;
                    }
                    break;
                // COLUMN-REVERSE -> PRIMARY AXIS
                case LayoutDirection.ColumnReverse:
                    switch(m_justifyContent)
                    {
                        case Justification.Start:
                            offset = -m_padding.top - contentHeight;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 1);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset += pivot + c.margins.bottom;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset += c.size.y - pivot + c.margins.top + m_innerSpacing;
                            }
                            break;
                        case Justification.Center:
                            offset = -contentHeight/2;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0.5f);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset += pivot + c.margins.bottom;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset += c.size.y - pivot + c.margins.top + m_innerSpacing;
                            }
                            break;
                        case Justification.End:
                            offset = m_padding.bottom;

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0);

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset += pivot + c.margins.bottom;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset += c.size.y - pivot + c.margins.top + m_innerSpacing;
                            }
                            break;
                        case Justification.SpaceBetween:
                            offset += m_padding.bottom;
                            leftover = _rect.rect.size.y - contentHeight - m_padding.top - m_padding.bottom;

                            float count = childEndIdx - childStartIdx + 1;
                            if(count > 1)
                                spacing = leftover / (count - ignoreCount - 1);

                            for(int i = childStartIdx; i <= childEndIdx; i++) {
                                ChildInfo c = _children[i];
                                // skip disabled/ignore items
                                if(c.ignore)
                                    continue;

                                SetAnchorY(c.rect, 0);

                                if(index != 0) {
                                    offset += spacing;
                                }

                                float pivot = c.size.y * c.rect.pivot.y;
                                offset += pivot + c.margins.bottom;
                                Log($"position child \"{c.gameObject.name}\" at y: {offset}");
                                c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(offset);
                                offset += c.size.y - pivot + c.margins.top;

                                index++;
                            }
                            break;
                    }
                    break;
            }
        }

        private void AlignRowItem(ChildInfo c, float offset, float lineHeight) {
            float pivot = c.size.y * c.rect.pivot.y;
            float size = c.size.y + c.margins.top + c.margins.bottom;
            float leftover = lineHeight - size;

            float pos;
            switch(m_alignItems) {
                case Alignment.Start:
                    pos = offset - c.margins.top - (c.size.y - pivot);
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(pos);
                    break;
                case Alignment.Center:
                    pos = offset - leftover / 2 - c.margins.top - (c.size.y - pivot);
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(pos);
                    break;
                case Alignment.End:
                    pos = offset - leftover - c.margins.top - (c.size.y - pivot);
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetY(pos);
                    break;
            }
        }

        private void AlignColumnItem(ChildInfo c, float offset, float columnWidth) {
            float pivot = c.size.x * c.rect.pivot.x;
            float size = c.size.x + c.margins.left + c.margins.right;
            float leftover = columnWidth - size;

            float pos;
            switch(m_alignItems) {
                case Alignment.Start:
                    pos = offset + c.margins.left + pivot;
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(pos);
                    break;
                case Alignment.Center:
                    pos = offset + leftover / 2 + c.margins.left + pivot;
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(pos);
                    break;
                case Alignment.End:
                    pos = offset + leftover + c.margins.left + pivot;
                    Log($"position child \"{c.gameObject.name}\" at y: {pos}");
                    c.rect.anchoredPosition = c.rect.anchoredPosition.SetX(pos);
                    break;
            }
        }
        
        private void GrowChildrenHorizontal(float containerWidth, float contentWidth) {
            if(_growChildCount.x == 0) return;
            
            Log($"growing {_growChildCount.x} children horizontally (rect: {_rect.rect.size.x}, inner: {containerWidth}, content: {contentWidth})");
            
            float size;
            float flexTotal = 0;

            // GROW HORIZONTAL --> PRIMARY AXIS
            if(_isRowDirection) {
                // wrapped using rows
                if(_lines.Count > 0) {
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.x != SizingMode.Grow) 
                            continue;

                        float margins = c.margins.left + c.margins.right;
                        size = c.li.GrowHorizontal(true, containerWidth - margins);
                        Log($"grew \"{c.li.name}\" x axis ({size}) - margins: {c.margins.left}, {c.margins.right}");

                        c.size.x = size;
                        LineInfo line = _lines[c.lineIndex];
                        line.primarySize = size + margins;
                        _contentSize.x = Mathf.Max(_contentSize.x, line.primarySize);
                        _lines[c.lineIndex] = line;
                    }
                }
                // single row (no wrap)
                else {
                    // save total flex sum for size distribution
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.x != SizingMode.Grow)
                            continue;

                        flexTotal += c.li.flexibleWidth;
                    }

                    float leftover = containerWidth - contentWidth;

                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.x != SizingMode.Grow)
                            continue;

                        float margins = c.margins.left + c.margins.right;
                        
                        size = leftover * (c.li.flexibleWidth / flexTotal);
                        float actualSize = c.li.GrowHorizontal(true, size - margins);
                        c.size.x = actualSize;
                        
                        float finalWidth = actualSize + margins;
                        _contentSize.x += finalWidth;
                        leftover -= finalWidth;
                        
                        Log($"grew \"{c.li.name}\" x axis - item size: {actualSize} - outer size: {finalWidth} / {size} ({finalWidth/size * 100}%) - margins: {c.margins.left}, {c.margins.right}");
                        
                        flexTotal -= c.li.flexibleWidth;
                    }
                }
            }
            // GROW HORIZONTAL --> CROSS AXIS
            else {
                // wrapped using columns
                if(_lines.Count > 0) {
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.x != SizingMode.Grow) 
                            continue;

                        LineInfo line = _lines[c.lineIndex];
                        float margins = c.margins.left + c.margins.right;
                        size = c.li.GrowHorizontal(true, line.crossSize - margins);
                        Log($"grew \"{c.li.name}\" x axis ({size}) - margins: {c.margins.left}, {c.margins.right}");

                        c.size.x = size;
                    }
                }
                // single column (no wrap)
                else {
                    float crossSize = containerWidth;

                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.x != SizingMode.Grow)
                            continue;
                        
                        size = crossSize - c.margins.left - c.margins.right;
                        size = c.li.GrowHorizontal(true, size);
                        
                        Log($"grew \"{c.li.name}\" x axis ({size})");
                        
                        c.size.x = size;
                        _contentSize.x = Mathf.Max(size + c.margins.left + c.margins.bottom, _contentSize.x);
                    }
                }
            }
        }
        
        private void GrowChildrenVertical(float containerHeight, float contentHeight) {
            if(_growChildCount.y == 0) return;
            
            Log($"growing {_growChildCount.y} children vertically (rect: {_rect.rect.size.y}, inner: {_innerSize.y}, content: {_contentSize.y})");
            
            float size;
            float flexTotal = 0;
            
            // GROW VERTICAL --> CROSS AXIS
            if(_isRowDirection) {
                // wrapped using rows
                if(_lines.Count > 0) {
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.y != SizingMode.Grow)
                            continue;

                        LineInfo line = _lines[c.lineIndex];
                        float margins = c.margins.top + c.margins.bottom;
                        size = c.li.GrowVertical(true, line.crossSize - margins);
                        Log($"grew \"{c.li.name}\" y axis ({size}) - margins: {c.margins.top}, {c.margins.bottom}");

                        c.size.y = size;
                    }
                }
                // no wrap
                else {
                    float crossSize = containerHeight;

                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.y != SizingMode.Grow)
                            continue;

                        size = crossSize - c.margins.top - c.margins.bottom;
                        size = c.li.GrowVertical(true, size); 

                        Log($"grew \"{c.li.name}\" y axis ({size})");

                        c.size.y = size;
                        _contentSize.y = Mathf.Max(size + c.margins.top + c.margins.bottom, _contentSize.y);
                    }
                }
            }
            // GROW VERTICAL --> PRIMARY AXIS
            else {
                // wrapped using columns
                if(_lines.Count > 0) {
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.y != SizingMode.Grow)
                            continue;

                        float margins = c.margins.top + c.margins.bottom;
                        size = c.li.GrowVertical(true, containerHeight - margins);
                        Log($"grew \"{c.li.name}\" y axis ({size}) - margins: {c.margins.top}, {c.margins.bottom}");

                        c.size.y = size;
                        LineInfo line = _lines[c.lineIndex];
                        line.primarySize = size + margins;
                        _contentSize.y = Mathf.Max(_contentSize.y, line.primarySize);
                        _lines[c.lineIndex] = line;
                    }
                }
                // single column (no wrap)
                else {
                    // save total flex sum for size distribution
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.y != SizingMode.Grow)
                            continue;

                        flexTotal += c.li.flexibleHeight;
                    }
                    
                    float leftover = containerHeight - contentHeight;
                    
                    foreach(ChildInfo c in _children) {
                        if(!c.li || c.ignore || c.li.Sizing.y != SizingMode.Grow)
                            continue;

                        float margins = c.margins.top + c.margins.bottom;
                        
                        size = leftover * (c.li.flexibleHeight / flexTotal);
                        float actualSize = c.li.GrowVertical(true, size - margins);
                        c.size.y = actualSize;

                        float finalHeight = actualSize + margins;
                        _contentSize.y += finalHeight;
                        leftover -= finalHeight;
                        
                        Log($"grew \"{c.li.name}\" y axis - item size: {actualSize} - outer size: {finalHeight} / {size} ({finalHeight/size * 100}%) - margins: {c.margins.top}, {c.margins.bottom}");
                        
                        flexTotal -= c.li.flexibleHeight;
                    }
                }
            }
        }
        
        /// <summary>
        /// Splits overflowing children into lines, and returns the new content size
        /// </summary>
        private Vector2 PackLines() {
            Log("<color=white>Splitting items into lines</color>");
            
            LineInfo line = new LineInfo { firstItemIdx = 0 };
            
            float cursor = 0;
            int lineIndex = 0;
            
            foreach(ChildInfo c in _children) {
                if(c.ignore) {
                    line.ignoreCount++;
                    continue;
                }

                bool grow = c.li && c.li.Sizing.x == SizingMode.Grow;
                bool crossGrow = c.li && c.li.Sizing.y == SizingMode.Grow;

                // Grow child: occupies a line on its own. If current active line is not empty, close it first,
                // take grow to a new line and close immediately. Thus grow takes ownership of the entire line.
                if(grow) {
                    if(line.firstItemIdx == c.index) {
                        line.lastItemIdx = c.index;
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                    }
                    else {
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo {
                            firstItemIdx = c.index,
                            lastItemIdx = c.index,
                            itemCount = 1,
                            primarySize = 0,
                            crossSize = crossGrow ? 0 : c.size.y + c.margins.top + c.margins.bottom
                        };
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                    }

                    cursor = 0;
                    continue;
                }

                float childH = c.size.x + c.margins.left + c.margins.right;
                float childV = crossGrow ? 0 : c.size.y + c.margins.top + c.margins.bottom;
                
                float spacing = m_justifyContent == Justification.SpaceBetween ? 0 : m_innerSpacing;

                if(line.itemCount > 0) {
                    cursor += spacing;
                    line.primarySize += spacing;
                }
                
                // line needs to break
                if(cursor + childH > _innerSize.x) {
                    // this element is the first item AND too big
                    if(line.firstItemIdx == c.index) {
                        line.itemCount = 1;
                        line.primarySize = _innerSize.x;
                        line.crossSize = childV;
                        line.lastItemIdx = c.index;
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                        cursor = 0;
                    }
                    // this element runs off the end of the line normally -- move to new line and close current line
                    else {
                        line.primarySize -= spacing;
                        _lines.Add(line);
                        lineIndex++;
                        
                        line = new LineInfo {
                            firstItemIdx = c.index,
                            lastItemIdx = c.index,
                            itemCount = 1,
                            primarySize = childH,
                            crossSize = childV
                        };
                        c.lineIndex = lineIndex;
                        cursor = childH;
                    }
                }
                // element can be placed in the line normally
                else {
                    c.lineIndex = lineIndex;
                    line.lastItemIdx = c.index;
                    line.primarySize += childH;
                    line.crossSize = Mathf.Max(line.crossSize, childV);
                    line.itemCount++;
                    cursor += childH;
                }
            }
            
            if(line.itemCount > 0)
                _lines.Add(line);

            Log($"packed {_lines.Count} lines");
            int index = 0;
            foreach(LineInfo l in _lines) {
                Log($"line {index}: {l.itemCount} items - {l.primarySize}, {l.crossSize}");
                index++;
            }
            
            
            float maxLineSize = 0;
            foreach(LineInfo l in _lines) {
                maxLineSize = Mathf.Max(maxLineSize, l.primarySize);
            }

            float crossSize = m_lineSpacing * Mathf.Max(_lines.Count-1, 0);
            foreach(LineInfo l in _lines) {
                crossSize += l.crossSize;
            }
            Log($"total line height: {crossSize}");

            return new Vector2(maxLineSize, crossSize);
        }

        /// <summary>
        /// Splits overflowing children into columns, and returns the new content size
        /// </summary>
        private Vector2 PackColumns() {
            Log("<color=white>Splitting items into columns</color>");
            
            LineInfo line = new LineInfo { firstItemIdx = 0 };
            
            float cursor = 0;
            int lineIndex = 0;
            
            foreach(ChildInfo c in _children) {
                if(c.ignore) {
                    line.ignoreCount++;
                    continue;
                }

                bool grow = c.li && c.li.Sizing.y == SizingMode.Grow;
                bool crossGrow = c.li && c.li.Sizing.x == SizingMode.Grow;

                // Grow child: occupies a line on its own. If current active line is not empty, close it first,
                // take grow to a new line and close immediately. Thus grow takes ownership of the entire line.
                if(grow) {
                    if(line.firstItemIdx == c.index) {
                        line.lastItemIdx = c.index;
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                    }
                    else {
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo {
                            firstItemIdx = c.index,
                            lastItemIdx = c.index,
                            itemCount = 1,
                            primarySize = 0,
                            crossSize = crossGrow ? 0 : c.size.x + c.margins.left + c.margins.right
                        };
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                    }

                    cursor = 0;
                    continue;
                }

                float childH = crossGrow ? 0 : c.size.x + c.margins.left + c.margins.right;
                float childV = c.size.y + c.margins.top + c.margins.bottom;
                
                float spacing = line.itemCount == 0 || m_justifyContent == Justification.SpaceBetween ? 0 : m_innerSpacing;

                if(line.itemCount > 0) {
                    cursor += spacing;
                    line.primarySize += spacing;
                }
                
                // column needs to break
                if(cursor + childV > _innerSize.y) {
                    // this element is the first item AND too big
                    if(line.firstItemIdx == c.index) {
                        line.itemCount = 1;
                        line.primarySize = _innerSize.y;
                        line.crossSize = childH;
                        line.lastItemIdx = c.index;
                        c.lineIndex = lineIndex;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo { firstItemIdx = c.index+1 };
                        cursor = 0;
                    }
                    // this element runs off the end of the line normally
                    else {
                        line.primarySize -= spacing;
                        _lines.Add(line);
                        lineIndex++;
                        line = new LineInfo {
                            firstItemIdx = c.index,
                            lastItemIdx = c.index,
                            itemCount = 1,
                            primarySize = childV,
                            crossSize = childH
                        };
                        c.lineIndex = lineIndex;
                        cursor = childV;
                    }
                }
                // element can be added to the column normally
                else {
                    c.lineIndex = lineIndex;
                    line.lastItemIdx = c.index;
                    line.primarySize += childV;
                    line.crossSize = Mathf.Max(line.crossSize, childH);
                    line.itemCount++;
                    cursor += childV;
                }
            }
            
            if(line.itemCount > 0)
                _lines.Add(line);

            Log($"packed {_lines.Count} columns");
            int index = 0;
            foreach(LineInfo l in _lines) {
                Log($"line {index}: {l.itemCount} items - {l.primarySize}, {l.crossSize}");
                index++;
            }
            
            float maxLineSize = 0;
            foreach(LineInfo l in _lines) {
                maxLineSize = Mathf.Max(maxLineSize, l.primarySize);
            }

            float crossSize = m_lineSpacing * Mathf.Max(_lines.Count-1, 0);
            foreach(LineInfo l in _lines) {
                crossSize += l.crossSize;
            }

            return new Vector2(crossSize, maxLineSize);
        }
        #endregion
        
        public void QueueCacheRefresh() {
            _refreshCache = true;
            SetDirty();
        }
    }
}
