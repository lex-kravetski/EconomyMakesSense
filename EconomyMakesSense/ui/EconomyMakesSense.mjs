/*!
 * Cities: Skylines II UI Module
 *
 * Id: EconomyMakesSense
 * Version: 1.0.0
 * Dependencies:
 */
const register = (moduleRegistry) => {
  const React = window.React;
  const api = window["cs2/api"];
  const ui = window["cs2/ui"] || {};
  if (!React || !api) {
    console.error("[EconomyMakesSense] UI module registration stopped: React/API unavailable.", { react: !!React, api: !!api });
    return;
  }

  const { bindValue, trigger, useValue } = api;
  const h = React.createElement;
  const FocusDisabled = moduleRegistry.get("game-ui/common/focus/focus-key.ts", "FOCUS_DISABLED");
  const GameCheckbox = moduleRegistry.get("game-ui/common/input/toggle/checkbox/checkbox.tsx", "Checkbox");
  const GameDraggableValue = moduleRegistry.get("game-ui/common/input/draggable-value/draggable-value.tsx", "DraggableValue");
  const GameRow = moduleRegistry.get("game-ui/ui/layout.tsx", "Row");
  const reportedUiDiagnostics = new Set();
  const reportUiDiagnostic = (stage, details = {}) => {
    const message = JSON.stringify({ stage, ...details });
    if (reportedUiDiagnostics.has(message)) return;
    reportedUiDiagnostics.add(message);
    if (reportedUiDiagnostics.size > 200) reportedUiDiagnostics.clear();
    try { trigger("economymakessense", "uiDiagnostic", message); }
    catch (error) { console.error("[EconomyMakesSense] Could not send UI diagnostic to mod log.", error, message); }
  };
  const parseRows = (json, source) => {
    try {
      const payload = JSON.parse(json || "{}");
      if (!Array.isArray(payload.rows)) {
        reportUiDiagnostic("binding.schema", { source, payloadType: Array.isArray(payload) ? "array" : typeof payload, hasRowsArray: false, payloadLength: (json || "").length });
        return [];
      }
      return payload.rows;
    } catch (error) {
      reportUiDiagnostic("binding.parse_error", { source, error: String(error?.stack || error), payloadLength: (json || "").length, sample: (json || "").slice(0, 160) });
      return [];
    }
  };
  reportUiDiagnostic("module.register", { react: !!React, api: !!api, uiButton: !!ui.Button, uiPanel: !!ui.Panel, gameRow: !!GameRow });
  window.addEventListener("error", (event) => reportUiDiagnostic("window.error", {
    message: event.message || String(event.error || "unknown"), source: event.filename, line: event.lineno, column: event.colno,
  }));
  window.addEventListener("unhandledrejection", (event) => reportUiDiagnostic("window.unhandledrejection", {
    reason: String(event.reason?.stack || event.reason || "unknown"),
  }));

  // Shared button factory adapted from Replacement Solutions.
  const createButton = (label, onSelect, options = {}) => {
    const { variant = "flat", title, className, buttonProps = {}, fontSize, style = {} } = options;
    return ui.Button
      ? h(ui.Button, {
        ...buttonProps,
        variant,
        focusKey: FocusDisabled,
        title,
        tooltipLabel: title,
        onSelect,
        className: ["emsGameButton", className].filter(Boolean).join(" "),
        style: { fontSize, ...style },
      }, label)
      : h("button", { ...buttonProps, type: "button", title, onClick: onSelect, className: ["emsGameButton", className].filter(Boolean).join(" "), style: { fontSize, ...style } }, label);
  };

  const createDialogHeader = (title, onMouseDownCapture) => h("div", {
    className: "emsDialogHeader",
    "data-dialog-header": true,
    onMouseDownCapture,
  }, h("span", { className: "emsDialogHeaderTitle" }, title));

  const useDialogTitleAlignment = (open, frameRef) => {
    React.useEffect(() => {
      const root = frameRef.current;
      if (!open || !root) return undefined;
      const header = root.querySelector("[data-dialog-header]");
      const title = header?.querySelector(".emsDialogHeaderTitle");
      const target = root.querySelector("[data-dialog-title-align]");
      if (!title || !target) return undefined;
      const align = () => {
        title.style.transform = "";
        title.style.transform = `translateX(${target.getBoundingClientRect().left - title.getBoundingClientRect().left}px)`;
      };
      align();
      const observer = typeof ResizeObserver !== "undefined" ? new ResizeObserver(align) : null;
      observer?.observe(root);
      window.addEventListener("resize", align);
      return () => {
        observer?.disconnect();
        window.removeEventListener("resize", align);
        title.style.transform = "";
      };
    }, [open, frameRef]);
  };

  const formatResourceName = (name) => String(name || "")
    .replace(/([a-z0-9])([A-Z])/g, "$1 $2")
    .replace(/([A-Z])([A-Z][a-z])/g, "$1 $2");

  const formatTonnes = (gameKilograms) => {
    const value = Number(gameKilograms);
    if (!Number.isFinite(value) || value <= 0) return "";
    const tonnes = value / 1000;
    const maximumFractionDigits = tonnes < 10 ? 2 : tonnes < 100 ? 1 : 0;
    return tonnes.toLocaleString(undefined, { minimumFractionDigits: maximumFractionDigits, maximumFractionDigits });
  };
  const formatCount = (value) => !Number.isFinite(Number(value)) || Number(value) <= 0 ? "" : Number(value).toLocaleString();
  const formatPrice = (value) => !Number.isFinite(Number(value)) || Number(value) <= 0 ? "" : Number(value).toFixed(1);

  const createResourceIcon = (name, icon, className) => {
    const label = formatResourceName(name);
    const image = h("img", { className, src: icon, alt: label, "aria-label": label });
    const child = h("span", { className: "emsResourceIconTooltipTarget" }, image);
    return ui.Tooltip
      ? h(ui.Tooltip, { tooltip: h("div", { className: "emsResourceTooltip" }, label), delayTime: 0, hideOnInteraction: false }, child)
      : h("span", { className: "emsResourceIconTooltipTarget", title: label }, image);
  };

  const createResourceColumn = (minWidth) => ({
    key: "resource",
    label: "Resource",
    tooltip: "Resource name",
    minWidth,
    dynamicWidth: true,
  });

  const renderResourceCell = (row) => row.kind === "recipe" ? null : h("div", {
    className: "emsResourceCell",
    title: formatResourceName(row.name),
  },
  row.icon ? createResourceIcon(row.name, row.icon, "emsResourceIcon") : null,
  h("span", null, formatResourceName(row.name)));

  const measureResourceColumn = (root) => {
    const resourceCells = root ? Array.from(root.querySelectorAll(".emsTableCell-resource")) : [];
    const widestCell = resourceCells.reduce((widest, cell) => {
      const content = cell.querySelector(".emsResourceCell");
      const cellStyle = window.getComputedStyle(cell);
      const contentStyle = content ? window.getComputedStyle(content) : null;
      const padding = (parseFloat(cellStyle.paddingLeft) || 0) + (parseFloat(cellStyle.paddingRight) || 0);
      const gap = parseFloat(contentStyle?.columnGap || contentStyle?.gap || "0") || 0;
      const childWidths = content ? Array.from(content.children).reduce((sum, child) => sum + child.getBoundingClientRect().width, 0) : 0;
      return Math.max(widest, childWidths + gap * Math.max(0, (content?.children.length || 0) - 1) + padding);
    }, 0);
    const resourceHeading = root?.querySelector('[data-column-key="resource"]');
    const headingStyle = resourceHeading ? window.getComputedStyle(resourceHeading) : null;
    const context = document.createElement("canvas").getContext("2d");
    if (context && headingStyle) context.font = headingStyle.font;
    const headingLabel = resourceHeading?.textContent?.replace(/[▲▼]/g, "").trim() || "Resource";
    const headingTextWidth = context ? context.measureText(headingLabel).width : headingLabel.length * 8;
    const headingPadding = headingStyle ? (parseFloat(headingStyle.paddingLeft) || 0) + (parseFloat(headingStyle.paddingRight) || 0) : 16;
    const headingGap = parseFloat(headingStyle?.gap || "0") || 6;
    const sortMark = resourceHeading?.querySelector(".emsSortMark");
    const sortMarkWidth = Math.max(sortMark?.getBoundingClientRect().width || 0, 12);
    const width = Math.ceil(Math.max(widestCell + 18, headingTextWidth + headingPadding + headingGap + sortMarkWidth + 8));
    return { width: Math.max(180, width), rowsMeasured: resourceCells.length, widestCell, headingWidth: resourceHeading?.scrollWidth ?? 0 };
  };

  // Numeric edit helper and draggable arrow control copied in spirit from the
  // Replacement Solutions vector editor; the data binding is supplied by callers.
  const NumericEditBox = ({ value, onValueChange, formatValue = (number) => String(number), ...inputProps }) => {
    const [draft, setDraft] = React.useState(() => formatValue(Number(value)));
    const focused = React.useRef(false);
    const currentValue = React.useRef(Number(value));
    currentValue.current = Number(value);
    React.useEffect(() => {
      if (!focused.current) setDraft(formatValue(Number(value)));
    }, [value, formatValue]);
    return h("input", {
      ...inputProps,
      type: inputProps.type === "number" ? "text" : inputProps.type,
      inputMode: inputProps.type === "number" ? "decimal" : inputProps.inputMode,
      value: draft,
      onFocus: (event) => { focused.current = true; inputProps.onFocus?.(event); },
      onDoubleClick: (event) => { event.currentTarget.select(); inputProps.onDoubleClick?.(event); },
      onChange: (event) => {
        const text = event.target.value;
        setDraft(text);
        if (text.trim() === "") return;
        const parsed = Number(text);
        if (Number.isFinite(parsed) && parsed !== currentValue.current) onValueChange(parsed);
      },
      onBlur: (event) => {
        focused.current = false;
        const parsed = Number(draft);
        const resolved = draft.trim() !== "" && Number.isFinite(parsed) ? parsed : currentValue.current;
        if (resolved !== currentValue.current) onValueChange(resolved);
        setDraft(formatValue(resolved));
        inputProps.onBlur?.(event);
      },
    });
  };

  const createNumericEditor = (value, onChange, { min = -Infinity, max = Infinity, step = 1 } = {}) => {
    const clamp = (next) => Math.max(min, Math.min(max, next));
    const onDrag = (current, delta) => clamp(current + delta * step * 10);
    return h("div", { className: "emsNumericEditor", "data-dialog-min-width": true },
      GameDraggableValue
        ? h(GameDraggableValue, { value, disabled: false, className: "emsDragValue", dragTransformation: onDrag, onChange }, "↔")
        : h("span", { className: "emsDragFallback", title: "Drag or use the arrow buttons" }, "↔"),
      createButton("−", () => onChange(clamp(value - step)), { className: "emsStepButton", title: "Decrease" }),
      h(NumericEditBox, { type: "number", min, max, step, value, onValueChange: (next) => onChange(clamp(next)), className: "emsNumberInput" }),
      createButton("+", () => onChange(clamp(value + step)), { className: "emsStepButton", title: "Increase" }));
  };

  const DataTable = ({ columns, rows, tableKey, onResourceWidthMeasured }) => {
    const tableRef = React.useRef(null);
    const bodyScrollRef = React.useRef(null);
    const [sort, setSort] = React.useState({ key: "resource", direction: 1, default: true });
    const clearSort = () => setSort(null);
    const minWidth = columns.reduce((sum, column) => sum + column.minWidth, 0);
    const resourceNamesSignature = rows.map((row) => `${row.resource || ""}:${row.name || ""}:${row.kind || ""}`).join("|");
    const sortedRows = sort
      ? (() => {
        const groups = [];
        if (tableKey === "production" || tableKey === "storage") {
          for (const row of rows) {
            const previous = groups[groups.length - 1];
            if (previous && previous.key === row.groupKey) previous.rows.push(row);
            else groups.push({ key: row.groupKey, rows: [row], categoryOrder: row.categoryOrder ?? 0, index: groups.length });
          }
        } else {
          rows.forEach((row, index) => groups.push({ key: row.resource ?? index, rows: [row], categoryOrder: row.categoryOrder ?? 0, index }));
        }
        const readValue = (group) => {
          const row = group.rows.find((item) => item[sort.key] != null && item[sort.key] !== "") || group.rows[0];
          const value = sort.key === "resource" ? formatResourceName(row?.name) : row?.[sort.key];
          return Array.isArray(value)
            ? value.map((amount) => `${amount.name || ""}:${Number(amount.amount) || 0}`).join("|")
            : value;
        };
        const comparison = (left, right) => typeof left === "number" && typeof right === "number"
          ? left - right
          : String(left ?? "").localeCompare(String(right ?? ""), undefined, { numeric: true, sensitivity: "base" });
        return groups.sort((a, b) => {
          if (a.categoryOrder !== b.categoryOrder)
            return a.categoryOrder - b.categoryOrder;
          const result = comparison(readValue(a), readValue(b));
          return (result === 0 ? a.index - b.index : result) * sort.direction;
        }).flatMap((group) => group.rows);
      })()
      : rows;
    const renderAmountList = (amounts, keyPrefix) => h("div", { className: "emsRecipeList" }, (amounts || []).map((amount, index) => h("span", { className: "emsRecipe", key: `${keyPrefix}-${index}` },
      createResourceIcon(amount.name, amount.icon, "emsRecipeIcon"),
      h("span", { className: "emsRecipeTerm" }, ` ${formatTonnes(amount.amount)}`))));
    const cell = (column, row) => {
      if (column.key === "resource") return renderResourceCell(row);
      if (column.key === "from") return row.kind === "recipe" || row.recipe ? (row.from?.length ? renderAmountList(row.from, `${row.id}-from`) : "") : null;
      if (column.key === "to") return row.kind === "recipe" || row.recipe ? (row.to?.length ? renderAmountList(row.to, `${row.id}-to`) : "") : null;
      if (column.key === "inputPerMonth") return row.inputPerMonth?.length ? renderAmountList(row.inputPerMonth, `${row.id}-input`) : "";
      if (column.key === "productionPerMonthPerWorker") return row.kind === "recipe" || row.recipe ? row.productionPerMonthPerWorker : null;
      if (row.kind === "recipe" && ["productionPerMonth", "asMaterialPerMonth", "retailSellsPerMonth", "warehouseStored", "industrialStored", "retailStored", "companies", "workers"].includes(column.key)) return null;
      return column.render ? column.render(row[column.key], row) : (row[column.key] ?? "");
    };
    const rowStyle = { width: "100%" };
    const cellStyle = (column) => ({ minWidth: `${column.minWidth}px`, flex: "1 0 0" });
    React.useEffect(() => {
      reportUiDiagnostic("table.data", { table: tableKey, rows: rows.length, columns: columns.length, minimumWidth: minWidth, sortedRows: sortedRows.length });
      const frame = window.requestAnimationFrame(() => {
        const root = tableRef.current;
        const table = root;
        const scroller = bodyScrollRef.current;
        const images = root ? Array.from(root.querySelectorAll("img")) : [];
        const resourceMeasurement = measureResourceColumn(root);
        onResourceWidthMeasured?.(tableKey, resourceMeasurement.width);
        reportUiDiagnostic("resource.width", { table: tableKey, ...resourceMeasurement });
        reportUiDiagnostic("table.dom", {
          table: tableKey,
          renderedRows: root?.querySelectorAll(".emsTableRow").length ?? -1,
          renderedCells: root?.querySelectorAll(".emsTableCell").length ?? -1,
          tableWidth: Math.round(table?.getBoundingClientRect().width ?? 0),
          tableHeight: Math.round(table?.getBoundingClientRect().height ?? 0),
          scrollerWidth: Math.round(scroller?.getBoundingClientRect().width ?? 0),
          scrollerHeight: Math.round(scroller?.getBoundingClientRect().height ?? 0),
          images: images.length,
          loadedImages: images.filter((image) => image.complete && image.naturalWidth > 0).length,
          brokenImages: images.filter((image) => image.complete && image.naturalWidth === 0).length,
          display: table ? window.getComputedStyle(table).display : "missing",
          visibility: table ? window.getComputedStyle(table).visibility : "missing",
        });
      });
      return () => window.cancelAnimationFrame(frame);
    }, [tableKey, resourceNamesSignature, columns.length, minWidth, sortedRows.length, onResourceWidthMeasured]);
    const tableRows = [];
    let previousCategory = null;
    sortedRows.forEach((row) => {
      if (row.category !== previousCategory) {
        tableRows.push({ kind: "category", category: row.category, id: `category-${row.category}` });
        previousCategory = row.category;
      }
      tableRows.push(row);
    });
    return h("div", { className: "emsTableViewport", ref: tableRef, role: "table", "aria-label": tableKey },
      h("div", { className: "emsTableHeaderViewport" },
      h("div", { className: "emsTableHeaderContent", style: { minWidth: `${minWidth}px`, width: "100%" } },
          h(GameRow || "div", { className: "emsTableHeader", style: rowStyle, role: "row" }, columns.map((column) => {
          const active = sort?.key === column.key;
          const nextSort = () => setSort(!active ? { key: column.key, direction: -1 } : sort.default ? { key: column.key, direction: -1 } : sort.direction === -1 ? { key: column.key, direction: 1 } : null);
          return h("button", {
            className: `emsTableHeading${active ? " emsTableHeadingSorted" : ""}`,
            key: column.key,
            title: column.tooltip,
            "data-column-key": column.key,
            type: "button",
            role: "columnheader",
            style: cellStyle(column),
            onClick: (event) => { if (event.button === 0) nextSort(); },
            onMouseDown: (event) => { if (event.button === 1) { event.preventDefault(); clearSort(); } },
            onContextMenu: (event) => { event.preventDefault(); clearSort(); },
          }, column.label, active ? h("span", { className: "emsSortMark" }, sort.direction === -1 ? "▼" : "▲") : null);
        })))),
      h(ui.Scrollable || "div", {
        className: `emsTableScroller${ui.Scrollable ? " emsNativeScrollable" : ""}`,
        ref: bodyScrollRef,
        vertical: true,
        horizontal: false,
        useNewStyle: true,
      }, h("div", { className: "emsTableBody", style: { minWidth: `${minWidth}px` } },
        sortedRows.length ? tableRows.map((row, rowIndex) => row.kind === "category"
          ? h("div", { className: "emsTableCategory", key: row.id, role: "row" }, row.category)
          : h(GameRow || "div", { className: `emsTableRow${rowIndex % 2 ? " emsTableRowAlt" : ""}${row.kind === "recipe" ? " emsTableRecipeRow" : ""}`, style: rowStyle, key: row.id ?? row.resource ?? rowIndex, role: "row" },
            columns.map((column) => h("div", { className: `emsTableCell emsTableCell-${column.key}`, style: cellStyle(column), key: column.key, role: "cell", title: column.cellTooltip ? column.cellTooltip(row) : undefined }, cell(column, row)))))
          : h("div", { className: "emsTableEmpty" }, "No resources match this filter."))));
  };

  const dialogOpen$ = bindValue("economymakessense", "dialogOpen", false);
  const activeTab$ = bindValue("economymakessense", "activeTab", "prices");
  const pricesDialogX$ = bindValue("economymakessense", "pricesDialogX", -1);
  const pricesDialogY$ = bindValue("economymakessense", "pricesDialogY", -1);
  const pricesDialogWidth$ = bindValue("economymakessense", "pricesDialogWidth", -1);
  const pricesDialogHeight$ = bindValue("economymakessense", "pricesDialogHeight", -1);
  const productionDialogX$ = bindValue("economymakessense", "productionDialogX", -1);
  const productionDialogY$ = bindValue("economymakessense", "productionDialogY", -1);
  const productionDialogWidth$ = bindValue("economymakessense", "productionDialogWidth", -1);
  const productionDialogHeight$ = bindValue("economymakessense", "productionDialogHeight", -1);
  const storageDialogX$ = bindValue("economymakessense", "storageDialogX", -1);
  const storageDialogY$ = bindValue("economymakessense", "storageDialogY", -1);
  const storageDialogWidth$ = bindValue("economymakessense", "storageDialogWidth", -1);
  const storageDialogHeight$ = bindValue("economymakessense", "storageDialogHeight", -1);
  const dialogFontSize$ = bindValue("economymakessense", "dialogFontSize", 100);
  const realtime$ = bindValue("economymakessense", "realtime", false);
  const resourceFilter$ = bindValue("economymakessense", "resourceFilter", "all");
  const pricesRows$ = bindValue("economymakessense", "pricesRows", "[]");
  const productionRows$ = bindValue("economymakessense", "productionRows", "[]");

  const ToolbarButton = () => {
    const open = useValue(dialogOpen$);
    const props = {
      variant: "floating",
      src: "coui://economymakessense/images/EconomyMakesSense_Icon.svg",
      selected: open,
      tooltipLabel: "Economy Makes Sense",
      onSelect: () => trigger("economymakessense", "toggleDialog"),
    };
    return ui.Button
      ? h(ui.Button, props)
      : h("button", { className: "emsToolbarFallback", onClick: props.onSelect, title: props.tooltipLabel }, "¤");
  };

  const Dialog = () => {
    const open = useValue(dialogOpen$);
    const activeTab = useValue(activeTab$);
    const pricesSavedX = useValue(pricesDialogX$);
    const pricesSavedY = useValue(pricesDialogY$);
    const pricesSavedWidth = useValue(pricesDialogWidth$);
    const pricesSavedHeight = useValue(pricesDialogHeight$);
    const productionSavedX = useValue(productionDialogX$);
    const productionSavedY = useValue(productionDialogY$);
    const productionSavedWidth = useValue(productionDialogWidth$);
    const productionSavedHeight = useValue(productionDialogHeight$);
    const storageSavedX = useValue(storageDialogX$);
    const storageSavedY = useValue(storageDialogY$);
    const storageSavedWidth = useValue(storageDialogWidth$);
    const storageSavedHeight = useValue(storageDialogHeight$);
    const fontSizePercent = useValue(dialogFontSize$);
    const fontScale = Math.max(0.8, Math.min(2, (Number(fontSizePercent) || 100) / 100));
    const scaledFontSize = `${Math.round(13 * fontScale * 100) / 100}rem`;
    const resourceFilter = useValue(resourceFilter$);
    const realtime = useValue(realtime$);
    const pricesData = useValue(pricesRows$);
    const productionData = useValue(productionRows$);
    const selectedTab = activeTab === "production" || activeTab === "storage" ? activeTab : "prices";
    const savedX = selectedTab === "prices" ? pricesSavedX : selectedTab === "storage" ? storageSavedX : productionSavedX;
    const savedY = selectedTab === "prices" ? pricesSavedY : selectedTab === "storage" ? storageSavedY : productionSavedY;
    const savedWidth = selectedTab === "prices" ? pricesSavedWidth : selectedTab === "storage" ? storageSavedWidth : productionSavedWidth;
    const savedHeight = selectedTab === "prices" ? pricesSavedHeight : selectedTab === "storage" ? storageSavedHeight : productionSavedHeight;
    const priceRows = React.useMemo(() => parseRows(pricesData, "pricesRows"), [pricesData]);
    const productionRows = React.useMemo(() => parseRows(productionData, "productionRows"), [productionData]);
    const [measuredResourceColumnWidths, setMeasuredResourceColumnWidths] = React.useState({});
    const resourceColumnMinWidth = Math.max(180, ...Object.values(measuredResourceColumnWidths));
    const onResourceWidthMeasured = React.useCallback((tableKey, measuredWidth) => {
      setMeasuredResourceColumnWidths((current) => {
        const nextWidth = Math.max(current[tableKey] || 0, measuredWidth || 0);
        return current[tableKey] === nextWidth ? current : { ...current, [tableKey]: nextWidth };
      });
    }, []);
    const tabBarRef = React.useRef(null);
    const tabListRef = React.useRef(null);
    const headerActionsRef = React.useRef(null);
    const [tabBarMinimumWidth, setTabBarMinimumWidth] = React.useState(0);
    const dialogRef = React.useRef(null);
    const previousTab = React.useRef(selectedTab);
    const [position, setPosition] = React.useState(null);
    const [size, setSize] = React.useState(null);

    const basePriceColumns = [
      createResourceColumn(resourceColumnMinWidth),
      { key: "currentPrice", label: "Current Price", tooltip: "Current buyer price per resource unit", minWidth: 120, render: formatPrice },
      { key: "initialPrice", label: "Base Price", tooltip: "Initial producer price per resource unit, before the commercial markup", minWidth: 110, render: formatPrice },
      { key: "markup", label: "Store Markup", tooltip: "Commercial markup added per resource unit", minWidth: 120, render: formatPrice },
      { key: "tradeCost", label: "Trade Cost", tooltip: "Average import-side trade cost per resource unit from city trade data", minWidth: 120, render: formatPrice },
    ];
    const baseProductionColumns = [
      createResourceColumn(resourceColumnMinWidth),
      { key: "inputPerMonth", label: "Input", tooltip: "Resources consumed per in-game month. Resource order follows the production recipes. Quantities are shown in tonnes.", minWidth: 150 },
      { key: "productionPerMonth", label: "Output", tooltip: "Total observed output per in-game month in tonnes", minWidth: 110, render: formatTonnes },
      { key: "asMaterialPerMonth", label: "As Material", tooltip: "Tonnes used to produce other resources per in-game month, including production of intangible resources", minWidth: 125, render: formatTonnes },
      { key: "retailSellsPerMonth", label: "Retail Sells", tooltip: "Resident purchases per in-game month, used as the retail sales measure; the game does not separate retail sellers in this statistic", minWidth: 125, render: formatTonnes },
      { key: "workers", label: "Workers", tooltip: "Workers currently employed in production of this resource", minWidth: 105, render: formatCount },
      { key: "companies", label: "Companies", tooltip: "Companies currently producing this resource", minWidth: 105, render: formatCount },
      { key: "from", label: "From", tooltip: "Recipe input resources and quantities", minWidth: 145 },
      { key: "to", label: "To", tooltip: "Recipe output resource and quantity", minWidth: 115 },
      { key: "productionPerMonthPerWorker", label: "Per Worker", tooltip: "Recipe output in tonnes per in-game month for a standard worker at 100% efficiency", minWidth: 100, render: formatTonnes },
    ];
    const baseStorageColumns = [
      createResourceColumn(resourceColumnMinWidth),
      { key: "warehouseStored", label: "Warehouses", tooltip: "Current tonnes stored in warehouses", minWidth: 115, render: formatTonnes },
      { key: "industrialStored", label: "Ind. Stored", tooltip: "Current tonnes stored at industrial companies, excluding warehouses", minWidth: 115, render: formatTonnes },
      { key: "retailStored", label: "Ret. Stored", tooltip: "Current tonnes stored at retail companies", minWidth: 110, render: formatTonnes },
      { key: "cargoTerminalStored", label: "Cargo Terminals", tooltip: "Current tonnes stored across in-city cargo terminals; outside connections are excluded", minWidth: 145, render: formatTonnes },
    ];
    const scaleColumns = (source) => source.map((column) => ({
      ...column,
      minWidth: Math.max(
        column.dynamicWidth ? column.minWidth : Math.round(column.minWidth * fontScale),
        Math.ceil(column.label.length * 8 * fontScale + 24),
      ),
    }));
    const priceColumns = scaleColumns(basePriceColumns);
    const productionColumns = scaleColumns(baseProductionColumns);
    const storageColumns = scaleColumns(baseStorageColumns);
    const priceMinWidth = priceColumns.reduce((sum, column) => sum + column.minWidth, 0) + 96;
    const productionMinWidth = productionColumns.reduce((sum, column) => sum + column.minWidth, 0) + 96;
    const storageMinWidth = storageColumns.reduce((sum, column) => sum + column.minWidth, 0) + 96;
    const tableMinimumWidth = selectedTab === "production" ? productionMinWidth : selectedTab === "storage" ? storageMinWidth : priceMinWidth;
    const minimumWidth = Math.min(Math.max(tableMinimumWidth, tabBarMinimumWidth), Math.max(320, window.innerWidth - 16));
    const maximumWidth = Math.max(minimumWidth, window.innerWidth - 16);
    const maximumHeight = Math.max(200, window.innerHeight - 16);
    const defaultWidth = Math.min(maximumWidth, Math.max(minimumWidth, Math.round(window.innerWidth * 0.5)));
    const defaultTop = Math.round(window.innerHeight * 0.05);
    const defaultHeight = Math.min(maximumHeight, Math.max(200, window.innerHeight - defaultTop - Math.round(window.innerHeight * 0.15)));
    const width = Math.min(maximumWidth, Math.max(minimumWidth, size?.width ?? (savedWidth > 0 ? savedWidth : defaultWidth)));
    const height = Math.min(maximumHeight, Math.max(200, size?.height ?? (savedHeight > 0 ? savedHeight : defaultHeight)));
    const resolvedX = savedX >= 0 ? savedX : Math.round(window.innerWidth - width);
    const resolvedY = savedY >= 0 ? savedY : defaultTop;
    const clampPosition = (x, y, w = width, hgt = height) => ({
      x: Math.max(0, Math.min(window.innerWidth - w, x)),
      y: Math.max(0, Math.min(window.innerHeight - hgt, y)),
    });
    const currentPosition = clampPosition(position?.x ?? resolvedX, position?.y ?? resolvedY);

    React.useEffect(() => {
      if (!open) return undefined;
      const tabChanged = previousTab.current !== selectedTab;
      previousTab.current = selectedTab;
      const requestedWidth = savedWidth > 0
        ? Math.max(tabChanged ? 0 : (size?.width ?? 0), savedWidth)
        : defaultWidth;
      const nextWidth = Math.min(maximumWidth, Math.max(minimumWidth, requestedWidth));
      const nextHeight = Math.min(maximumHeight, Math.max(200, savedHeight > 0 ? savedHeight : defaultHeight));
      const nextPosition = clampPosition(savedX >= 0 ? savedX : window.innerWidth - nextWidth, savedY >= 0 ? savedY : defaultTop, nextWidth, nextHeight);
      setSize({ width: nextWidth, height: nextHeight });
      setPosition(nextPosition);
      if (savedWidth !== nextWidth || savedHeight !== nextHeight)
        trigger("economymakessense", "setDialogSize", `${selectedTab},${Math.round(nextWidth)},${Math.round(nextHeight)}`);
      if (savedX !== nextPosition.x || savedY !== nextPosition.y)
        trigger("economymakessense", "setDialogPosition", `${selectedTab},${Math.round(nextPosition.x)},${Math.round(nextPosition.y)}`);
      return undefined;
    }, [open, selectedTab, pricesSavedX, pricesSavedY, pricesSavedWidth, pricesSavedHeight, productionSavedX, productionSavedY, productionSavedWidth, productionSavedHeight, storageSavedX, storageSavedY, storageSavedWidth, storageSavedHeight, fontSizePercent, minimumWidth, defaultWidth, maximumWidth, maximumHeight]);

    const beginDrag = (event) => {
      if (event.button !== 0 || event.target.closest("button")) return;
      const rect = dialogRef.current?.getBoundingClientRect();
      if (!rect) return;
      const startX = event.clientX;
      const startY = event.clientY;
      const move = (e) => setPosition(clampPosition(rect.left + e.clientX - startX, rect.top + e.clientY - startY));
      const end = (e) => {
        window.removeEventListener("mousemove", move);
        window.removeEventListener("mouseup", end);
        const next = clampPosition(rect.left + e.clientX - startX, rect.top + e.clientY - startY);
        setPosition(next);
        trigger("economymakessense", "setDialogPosition", `${selectedTab},${Math.round(next.x)},${Math.round(next.y)}`);
      };
      window.addEventListener("mousemove", move);
      window.addEventListener("mouseup", end);
    };

    const beginResize = (event, fromLeft = false) => {
      event.preventDefault();
      event.stopPropagation();
      const startX = event.clientX;
      const startY = event.clientY;
      const startWidth = width;
      const startHeight = height;
      const startXPosition = currentPosition.x;
      const move = (e) => {
        const nextWidth = Math.max(minimumWidth, Math.min(maximumWidth, startWidth + (e.clientX - startX) * (fromLeft ? -1 : 1)));
        const nextHeight = Math.max(200, Math.min(maximumHeight, startHeight + e.clientY - startY));
        setSize({ width: nextWidth, height: nextHeight });
        if (fromLeft) setPosition((current) => ({ ...(current || currentPosition), x: startXPosition + startWidth - nextWidth }));
      };
      const end = (e) => {
        window.removeEventListener("mousemove", move);
        window.removeEventListener("mouseup", end);
        const nextWidth = Math.max(minimumWidth, Math.min(maximumWidth, Math.round(startWidth + (e.clientX - startX) * (fromLeft ? -1 : 1))));
        const nextHeight = Math.max(200, Math.min(maximumHeight, Math.round(startHeight + e.clientY - startY)));
        setSize({ width: nextWidth, height: nextHeight });
        trigger("economymakessense", "setDialogSize", `${selectedTab},${nextWidth},${nextHeight}`);
        if (fromLeft) {
          const nextX = Math.max(0, Math.round(startXPosition + startWidth - nextWidth));
          setPosition((current) => ({ ...(current || currentPosition), x: nextX }));
          trigger("economymakessense", "setDialogPosition", `${selectedTab},${nextX},${Math.round(currentPosition.y)}`);
        }
      };
      window.addEventListener("mousemove", move);
      window.addEventListener("mouseup", end);
    };

    useDialogTitleAlignment(open, dialogRef);

    React.useEffect(() => {
      if (!open) return undefined;
      const frame = window.requestAnimationFrame(() => {
        const tabBar = tabBarRef.current;
        const tabList = tabListRef.current;
        const actions = headerActionsRef.current;
        if (!tabBar || !tabList || !actions) return;
        const gap = parseFloat(window.getComputedStyle(tabBar).columnGap) || 0;
        const required = Math.ceil(tabList.scrollWidth + actions.scrollWidth + gap + 34 * fontScale);
        setTabBarMinimumWidth((current) => current === required ? current : required);
      });
      return () => window.cancelAnimationFrame(frame);
    }, [open, fontSizePercent]);

    const tabs = [["prices", "Prices"], ["production", "Production"], ["storage", "Storage"]];
    const filterRows = (rows) => rows.filter((row) => resourceFilter === "all" || (resourceFilter === "consumer" ? row.consumer : !row.consumer));
    const columns = selectedTab === "production" ? productionColumns : selectedTab === "storage" ? storageColumns : priceColumns;
    const filteredRows = filterRows(selectedTab === "prices" ? priceRows : productionRows).slice().sort((left, right) => {
      const categoryDifference = (left.categoryOrder ?? 0) - (right.categoryOrder ?? 0);
      return categoryDifference || formatResourceName(left.name).localeCompare(formatResourceName(right.name), undefined, { sensitivity: "base" });
    });
    const rows = selectedTab === "production" ? filteredRows.flatMap((resourceRow) => {
      const recipes = resourceRow.recipes || [];
      const makeRecipeRow = (recipe, index, kind) => ({
        ...resourceRow,
        id: `${resourceRow.resource}-${kind}-${index}`,
        groupKey: resourceRow.resource,
        kind,
        inputPerMonth: kind === "recipe" || kind === "combined"
          ? (recipe.resourcesUsedPerMonth?.length ? recipe.resourcesUsedPerMonth : (recipe.inputs || []).map((input) => ({ ...input, amount: 0 })))
          : (resourceRow.inputResources || []),
        from: recipe.inputs || [],
        to: [{ name: resourceRow.name, icon: resourceRow.icon, amount: recipe.output }],
        productionPerMonthPerWorker: recipe.productionPerMonthPerWorker,
      });
      if (recipes.length === 1) return [{ ...makeRecipeRow(recipes[0], 0, "combined"), recipe: true }];
      if (recipes.length === 0) return [{ ...resourceRow, id: `${resourceRow.resource}-summary`, groupKey: resourceRow.resource, kind: "resource", inputPerMonth: resourceRow.inputResources || [] }];
      return [
        { ...resourceRow, id: `${resourceRow.resource}-summary`, groupKey: resourceRow.resource, kind: "resource", inputPerMonth: resourceRow.inputResources || [] },
        ...recipes.map((recipe, index) => makeRecipeRow(recipe, index, "recipe")),
      ];
    }) : filteredRows;
    React.useEffect(() => {
      reportUiDiagnostic("dialog.data", {
        open,
        activeTab,
        selectedTab,
        resourceFilter,
        pricesPayloadChars: (pricesData || "").length,
        productionPayloadChars: (productionData || "").length,
        pricesRows: priceRows.length,
        productionRows: productionRows.length,
        visibleResources: filteredRows.length,
        renderedDataRows: rows.length,
        consumerRows: filteredRows.filter((row) => row.consumer).length,
        industrialRows: filteredRows.filter((row) => !row.consumer).length,
        firstVisibleResource: filteredRows[0]?.name || null,
        lastVisibleResource: filteredRows[filteredRows.length - 1]?.name || null,
        realtime,
        columns: columns.length,
        fontSizePercent,
      });
    }, [open, activeTab, selectedTab, resourceFilter, pricesData?.length, productionData?.length, priceRows.length, productionRows.length, rows.length, filteredRows.length, columns.length, fontSizePercent, realtime]);
    if (!open) return null;
    const body = h("div", { className: "emsDialogBody", style: { fontSize: scaledFontSize, "--ems-font-scale": fontScale } },
      h("div", { className: "emsTabBar", ref: tabBarRef },
        h("div", { className: "emsTabList", ref: tabListRef, role: "tablist", "aria-label": "Economy sections" },
          tabs.map(([id, label]) => createButton(label, () => trigger("economymakessense", "setActiveTab", id), {
          className: `emsTab${selectedTab === id ? " emsTabSelected" : ""}`,
          fontSize: scaledFontSize,
          buttonProps: { role: "tab", "aria-selected": selectedTab === id },
          }))),
        h("div", { className: "emsHeaderActions", ref: headerActionsRef },
          h("label", { className: "emsRealtimeControl", title: "Refresh the tables every three seconds while the dialog is open" },
            GameCheckbox
              ? h(GameCheckbox, { checked: realtime, focusKey: FocusDisabled, onChange: (value) => trigger("economymakessense", "setRealtime", !!value) })
              : h("input", { type: "checkbox", checked: realtime, onChange: (event) => trigger("economymakessense", "setRealtime", event.target.checked) }),
            h("span", null, "Realtime")),
          createButton("Refresh", () => trigger("economymakessense", "refreshData"), { className: "emsRefreshButton", fontSize: scaledFontSize, title: "Refresh the tables now" }))),
      h("div", { className: "emsFilterBar" }, [["all", "All"], ["consumer", "Consumer"], ["industrial", "Industrial"]].map(([id, label]) => createButton(label, () => trigger("economymakessense", "setResourceFilter", id), {
        className: `emsFilter${resourceFilter === id ? " emsFilterSelected" : ""}`,
        title: `Show ${label.toLowerCase()} resources`,
        fontSize: scaledFontSize,
      }))),
      h("section", { className: "emsPage", role: "tabpanel" }, h(DataTable, {
        key: `${selectedTab}-${resourceFilter}`,
        columns,
        rows,
        tableKey: selectedTab,
        onResourceWidthMeasured,
      })));

    const resizeCorners = h(React.Fragment, null,
      h("div", { className: "emsResizeCorner emsResizeLeft", onMouseDown: (event) => beginResize(event, true), title: "Drag to resize" }),
      h("div", { className: "emsResizeCorner emsResizeRight", onMouseDown: (event) => beginResize(event), title: "Drag to resize" }));
    const style = { left: `${currentPosition.x}px`, top: `${currentPosition.y}px`, width: `${width}px`, height: `${height}px` };
    const header = createDialogHeader("Economy Makes Sense", beginDrag);
    return h("div", { className: "emsDialogPositioner", style, ref: dialogRef },
      ui.Panel
        ? h(ui.Panel, { className: "emsNativePanel", header, onClose: () => trigger("economymakessense", "closeDialog") }, body)
        : h("section", { className: "emsFallbackPanel" },
          h("header", { className: "emsFallbackHeader" }, header,
            h("button", { className: "emsCloseButton", onMouseDown: (e) => e.stopPropagation(), onClick: () => trigger("economymakessense", "closeDialog"), title: "Close" }, "×")),
          body),
      resizeCorners);
  };

  // Keep the reusable numeric editor available to later economics controls.
  void createNumericEditor;
  moduleRegistry.append("GameTopLeft", ToolbarButton);
  moduleRegistry.append("Game", Dialog);
};

const hasCSS = true;
export { register as default, hasCSS };
