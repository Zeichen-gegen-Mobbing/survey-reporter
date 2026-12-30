import Badge from '@mui/material/Badge';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import {
  FilterPanelTrigger,
  GridClearIcon,
  GridFilterListIcon,
  GridSearchIcon,
  QuickFilter,
  QuickFilterClear,
  QuickFilterControl,
  Toolbar,
  ToolbarButton,
} from '@mui/x-data-grid';
import { localeText } from './dataGrid';

/** The grid's own toolbar can't show the search expanded. Without export (NFR-21). */
export function ClassToolbar() {
  return (
    <Toolbar>
      <Tooltip title={localeText.toolbarFilters}>
        <FilterPanelTrigger
          render={(props, { filterCount }) => (
            <ToolbarButton
              {...props}
              color={filterCount > 0 ? 'primary' : 'default'}
            >
              <Badge badgeContent={filterCount} color="primary" variant="dot">
                <GridFilterListIcon fontSize="small" />
              </Badge>
            </ToolbarButton>
          )}
        />
      </Tooltip>
      <QuickFilter
        expanded
        render={(props, { value }) => (
          <div {...props}>
            <QuickFilterControl
              autoFocus
              placeholder={localeText.toolbarQuickFilterPlaceholder}
              size="small"
              slotProps={{
                input: {
                  startAdornment: <GridSearchIcon fontSize="small" />,
                  endAdornment: value && (
                    <QuickFilterClear
                      render={
                        <IconButton
                          size="small"
                          edge="end"
                          aria-label={
                            localeText.toolbarQuickFilterDeleteIconLabel
                          }
                        >
                          <GridClearIcon fontSize="small" />
                        </IconButton>
                      }
                    />
                  ),
                },
              }}
            />
          </div>
        )}
      />
    </Toolbar>
  );
}
