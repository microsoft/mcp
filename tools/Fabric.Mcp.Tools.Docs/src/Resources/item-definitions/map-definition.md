# Map item definition

This article explains how to create and structure a Map item definition using the Microsoft Fabric REST API.

## Supported formats

Map items must be defined in **JSON** format.

## Definition structure

The definition consists of one required part and two optional parts as shown in the following table.

| Definition part path | Type | Required | Description |
|---|---|---|---|
| `map.json` | [MapDetails](#mapdetails) (JSON) | true | Contains the core map details that define the Map item. |
| `queries` | [Directory](#queries-directory-layersourcekql-file) | false | Contains a list of Kusto query files that are part of map layer sources. Each Kusto query file (.kql) belongs to an individual layer in the map item and must be named using the convention `layerSource-<layerSourceId>.kql`, where `<layerSourceId>` matches the corresponding layer source identifier in `map.json`. |
| `.platform`| [PlatformDetails](https://learn.microsoft.com/rest/api/fabric/articles/item-management/definitions/map-definition#platformdetails) (JSON) | false | Contains platform/environment metadata that describes the common details of the Map item. |

The service resolves layer queries by looking for files under the `queries` directory whose names follow this pattern. For example, a layer source with ID `00000000-0000-0000-0000-000000000000` in `map.json` is associated with the file `queries/layerSource-00000000-0000-0000-0000-000000000000.kql`.

## Definition example

```json
{
  "definition": {
    "parts": [
      {
        "path": "map.json",
        "payload": "ewogICIkc2NoZW1hIjogImh0dHBzOi8vZGV2ZWxvcGVyLm1pY3Jvc29mdC5jb20vanNvbi1zY2hlbWFzL2ZhYnJpYy9pdGVtL21hcC9kZWZpbml0aW9uLzIuMS4wL3NjaGVtYS5qc29uIiwKICAiYmFzZW1hcCI6IHt9LAogICJkYXRhU291cmNlcyI6IFtdLAogICJpY29uU291cmNlcyI6IFtdLAogICJsYXllclNvdXJjZXMiOiBbXSwKICAibGF5ZXJTZXR0aW5ncyI6IFtdCn0=",
        "payloadType": "InlineBase64"
      }
    ]
  }
}
```

### Definition example with optional definition parts

```json
{
  "definition": {
    "parts": [
      {
        "path": "map.json",
        "payload": "ewogICIkc2NoZW1hIjogImh0dHBzOi8vZGV2ZWxvcGVyLm1pY3Jvc29mdC5jb20vanNvbi1zY2hlbWFzL2ZhYnJpYy9pdGVtL21hcC9kZWZpbml0aW9uLzIuMS4wL3NjaGVtYS5qc29uIiwKICAiYmFzZW1hcCI6IHsKICAgICJvcHRpb25zIjogewogICAgICAic3R5bGUiOiAiZ3JheXNjYWxlX2RhcmsiLAogICAgICAic3R5bGVPdmVycmlkZXMiOiB7CiAgICAgICAgImFkbWluRGlzdHJpY3QyIjogewogICAgICAgICAgImJvcmRlclZpc2libGUiOiBmYWxzZQogICAgICAgIH0KICAgICAgfQogICAgfQogIH0sCiAgImRhdGFTb3VyY2VzIjogWwogICAgewogICAgICAiZGF0YXNvdXJjZUlkIjogImIxZDZlMGYyLTNhNGMtNGU1Zi04YTliLTBjMWQyZTNmNGE1YiIsCiAgICAgICJpdGVtIjogewogICAgICAgICJ3b3Jrc3BhY2VJZCI6ICJjNTI0OTZiNi0wNmE2LTRlYWUtYjY0Ni0zMTU1NDI1NTBhODUiLAogICAgICAgICJpdGVtSWQiOiAiMGVjYmFhODAtYTczZS00YjMwLWEzZjQtZTQxYzIwODZkNTRmIgogICAgICB9CiAgICB9LAogICAgewogICAgICAiZGF0YXNvdXJjZUlkIjogImMyZTdmMWEzLTRiNWQtNGY2YS05YjBjLTFkMmUzZjRhNWI2YyIsCiAgICAgICJpdGVtIjogewogICAgICAgICJ3b3Jrc3BhY2VJZCI6ICIwMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDAiLAogICAgICAgICJpdGVtSWQiOiAiNzY5YjVjM2EtYTlmYi05NzdiLTQ3NTItMDI5Y2NlNzk1NmE4IgogICAgICB9CiAgICB9LAogICAgewogICAgICAiZGF0YXNvdXJjZUlkIjogImQzZjhhMmI0LTVjNmUtNGE3Yi04YzFkLTJlM2Y0YTViNmM3ZCIsCiAgICAgICJjb25uZWN0aW9uIjogewogICAgICAgICJjb25uZWN0aW9uSWQiOiAiY2Q5OWYzNzktMTEwZi00NzE3LTgwM2MtOTBmYjRiYmQwYjRlIgogICAgICB9CiAgICB9LAogICAgewogICAgICAiZGF0YXNvdXJjZUlkIjogImU0YTliM2M1LTZkN2YtNGI4Yy05ZDJlLTNmNGE1YjZjN2Q4ZSIsCiAgICAgICJpdGVtIjogIiQoLyoqL1ZhcmlhYmxlc18xL2l0ZW0pIgogICAgfSwKICAgIHsKICAgICAgImRhdGFzb3VyY2VJZCI6ICJmNWIwYzRkNi03ZThhLTRjOWQtYWUzZi00YTViNmM3ZDhlOWYiLAogICAgICAiY29ubmVjdGlvbiI6ICIkKC8qKi9WYXJpYWJsZXNfMS9jb25uKSIKICAgIH0KICBdLAogICJpY29uU291cmNlcyI6IFsKICAgIHsKICAgICAgImlkIjogImIxZTljNGQyLTdhM2YtNGM4ZS05ZDIxLTVmNmE4YjNjMmUxMCIsCiAgICAgICJuYW1lIjogImN1c3RvbU1hcmtlciIsCiAgICAgICJ0eXBlIjogInBuZyIsCiAgICAgICJkYXRhc291cmNlSWQiOiAiYjFkNmUwZjItM2E0Yy00ZTVmLThhOWItMGMxZDJlM2Y0YTViIiwKICAgICAgInJlbGF0aXZlUGF0aCI6ICJGaWxlcy9pY29ucy9jdXN0b21NYXJrZXIucG5nIgogICAgfQogIF0sCiAgImxheWVyU291cmNlcyI6IFsKICAgIHsKICAgICAgImlkIjogIjE0YTliM2M1LTZkN2YtNGI4Yy05ZDJlLTNmNGE1YjZjN2Q4ZSIsCiAgICAgICJuYW1lIjogImNvdW50aWVzIiwKICAgICAgInR5cGUiOiAiZ2VvanNvbiIsCiAgICAgICJkYXRhc291cmNlSWQiOiAiZTRhOWIzYzUtNmQ3Zi00YjhjLTlkMmUtM2Y0YTViNmM3ZDhlIiwKICAgICAgInJlbGF0aXZlUGF0aCI6ICJGaWxlcy9jb3VudGllcy5nZW9qc29uIiwKICAgICAgInJlZnJlc2hJbnRlcnZhbE1zIjogMAogICAgfSwKICAgIHsKICAgICAgImlkIjogImY3Njc0MmNmLWMwYmQtNDQ0MC1hMDNkLTlhZjcxZmE2MzNhYiIsCiAgICAgICJuYW1lIjogImNvdW50aWVzIiwKICAgICAgInR5cGUiOiAiZ2VvanNvbiIsCiAgICAgICJkYXRhc291cmNlSWQiOiAiYjFkNmUwZjItM2E0Yy00ZTVmLThhOWItMGMxZDJlM2Y0YTViIiwKICAgICAgInJlbGF0aXZlUGF0aCI6ICJGaWxlcy9jb3VudGllcy5nZW9qc29uIiwKICAgICAgInJlZnJlc2hJbnRlcnZhbE1zIjogMAogICAgfSwKICAgIHsKICAgICAgImlkIjogImU3NzA0YjU5LTg1NDktNDhjOC05Y2Y3LTRkYTIxNDNlZGU1NCIsCiAgICAgICJuYW1lIjogImdldF9haXJwb3J0cyIsCiAgICAgICJ0eXBlIjogImt1c3RvIiwKICAgICAgImRhdGFzb3VyY2VJZCI6ICJjMmU3ZjFhMy00YjVkLTRmNmEtOWIwYy0xZDJlM2Y0YTViNmMiLAogICAgICAicmVmcmVzaEludGVydmFsTXMiOiAwCiAgICB9LAogICAgewogICAgICAiaWQiOiAiMWYzNzdjYWMtYzNlNS00YWM3LThjN2UtNDg4MjZiZWQzYmUyIiwKICAgICAgIm5hbWUiOiAiQmFzZW1hcCBIaWdoIERQSSIsCiAgICAgICJ0eXBlIjogImNvbm5lY3Rpb24iLAogICAgICAiZGF0YXNvdXJjZUlkIjogImY1YjBjNGQ2LTdlOGEtNGM5ZC1hZTNmLTRhNWI2YzdkOGU5ZiIsCiAgICAgICJyZWZyZXNoSW50ZXJ2YWxNcyI6IDAsCiAgICAgICJjb25uZWN0aW9uUmVzb3VyY2VJZCI6ICJibWFwaGlkcGkiCiAgICB9LAogICAgewogICAgICAiaWQiOiAiMmYzNzdjYWMtYzNlNS00YWM3LThjN2UtNDg4MjZiZWQzYmUyIiwKICAgICAgIm5hbWUiOiAiQmFzZW1hcCBIaWdoIERQSSIsCiAgICAgICJ0eXBlIjogImNvbm5lY3Rpb24iLAogICAgICAiZGF0YXNvdXJjZUlkIjogImQzZjhhMmI0LTVjNmUtNGE3Yi04YzFkLTJlM2Y0YTViNmM3ZCIsCiAgICAgICJyZWZyZXNoSW50ZXJ2YWxNcyI6IDAsCiAgICAgICJjb25uZWN0aW9uUmVzb3VyY2VJZCI6ICJibWFwaGlkcGkiCiAgICB9CiAgXSwKICAibGF5ZXJTZXR0aW5ncyI6IFsKICAgIHsKICAgICAgImlkIjogImE2MWNkNTFmLTY0YjQtNGMyZC05M2M5LTIzMTUxYWRmNzEyYiIsCiAgICAgICJuYW1lIjogImNvdW50aWVzLXZhciIsCiAgICAgICJzb3VyY2VJZCI6ICIxNGE5YjNjNS02ZDdmLTRiOGMtOWQyZS0zZjRhNWI2YzdkOGUiLAogICAgICAib3B0aW9ucyI6IHsKICAgICAgICAiY29sb3IiOiAiIzYzN0NFRiIsCiAgICAgICAgInR5cGUiOiAidmVjdG9yIiwKICAgICAgICAidmlzaWJsZSI6IHRydWUKICAgICAgfQogICAgfSwKICAgIHsKICAgICAgImlkIjogIjQ2MWNkNTFmLTY0YjQtNGMyZC05M2M5LTIzMTUxYWRmNzEyYiIsCiAgICAgICJuYW1lIjogImNvdW50aWVzIiwKICAgICAgInNvdXJjZUlkIjogImY3Njc0MmNmLWMwYmQtNDQ0MC1hMDNkLTlhZjcxZmE2MzNhYiIsCiAgICAgICJvcHRpb25zIjogewogICAgICAgICJjb2xvciI6ICIjNjM3Q0VGIiwKICAgICAgICAidHlwZSI6ICJ2ZWN0b3IiLAogICAgICAgICJ2aXNpYmxlIjogdHJ1ZQogICAgICB9CiAgICB9LAogICAgewogICAgICAiaWQiOiAiZjI0NmE5NjctMDM3MC00MTNlLTg1MzktZDJlZmIzZjhlZDEwIiwKICAgICAgIm5hbWUiOiAiZ2V0X2FpcnBvcnRzIiwKICAgICAgInNvdXJjZUlkIjogImU3NzA0YjU5LTg1NDktNDhjOC05Y2Y3LTRkYTIxNDNlZGU1NCIsCiAgICAgICJvcHRpb25zIjogewogICAgICAgICJjb2xvciI6ICIjQUU4QzAwIiwKICAgICAgICAidHlwZSI6ICJ2ZWN0b3IiLAogICAgICAgICJ2aXNpYmxlIjogdHJ1ZQogICAgICB9LAogICAgICAibGF0aXR1ZGVDb2x1bW5OYW1lIjogImxhdCIsCiAgICAgICJsb25naXR1ZGVDb2x1bW5OYW1lIjogImxvbmciCiAgICB9LAogICAgewogICAgICAiaWQiOiAiYWFjYWMzMzYtN2JkMC00ZGViLTlmNGQtMDAwYmFkNmY2MDY4IiwKICAgICAgIm5hbWUiOiAiQmFzZW1hcCBIaWdoIERQSSIsCiAgICAgICJzb3VyY2VJZCI6ICIxZjM3N2NhYy1jM2U1LTRhYzctOGM3ZS00ODgyNmJlZDNiZTIiLAogICAgICAic291cmNlTGF5ZXJJZCI6ICJjb25uZWN0aW9uIiwKICAgICAgIm9wdGlvbnMiOiB7CiAgICAgICAgInR5cGUiOiAicmFzdGVyIiwKICAgICAgICAidmlzaWJsZSI6IHRydWUsCiAgICAgICAgInNvdXJjZUxheWVyIjogImNvbm5lY3Rpb24iCiAgICAgIH0KICAgIH0sCiAgICB7CiAgICAgICJpZCI6ICJkYWNhYzMzNi03YmQwLTRkZWItOWY0ZC0wMDBiYWQ2ZjYwNjgiLAogICAgICAibmFtZSI6ICJCYXNlbWFwIEhpZ2ggRFBJIiwKICAgICAgInNvdXJjZUlkIjogIjJmMzc3Y2FjLWMzZTUtNGFjNy04YzdlLTQ4ODI2YmVkM2JlMiIsCiAgICAgICJzb3VyY2VMYXllcklkIjogImNvbm5lY3Rpb24iLAogICAgICAib3B0aW9ucyI6IHsKICAgICAgICAidHlwZSI6ICJyYXN0ZXIiLAogICAgICAgICJ2aXNpYmxlIjogdHJ1ZSwKICAgICAgICAic291cmNlTGF5ZXIiOiAiY29ubmVjdGlvbiIKICAgICAgfQogICAgfQogIF0KfQ==",
        "payloadType": "InlineBase64"
      },
      {
        "path": "queries/layerSource-e7704b59-8549-48c8-9cf7-4da2143ede54.kql",
        "payload": "dGFiMQp8IHdoZXJlIENvbHVtbjkgPiAwIGFuZCBDb2x1bW45IDwgMjAw",
        "payloadType": "InlineBase64"
      },
      {
        "path": ".platform",
        "payload": "ewogICIkc2NoZW1hIjogImh0dHBzOi8vZGV2ZWxvcGVyLm1pY3Jvc29mdC5jb20vanNvbi1zY2hlbWFzL2ZhYnJpYy9naXRJbnRlZ3JhdGlvbi9wbGF0Zm9ybVByb3BlcnRpZXMvMi4wLjAvc2NoZW1hLmpzb24iLAogICJtZXRhZGF0YSI6IHsKICAgICJ0eXBlIjogIk1hcCIsCiAgICAiZGlzcGxheU5hbWUiOiAibWFwX2FsbGNvbm5lY3Rpb25zIgogIH0sCiAgImNvbmZpZyI6IHsKICAgICJ2ZXJzaW9uIjogIjIuMCIsCiAgICAibG9naWNhbElkIjogIjAwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwMCIKICB9Cn0=",
        "payloadType": "InlineBase64"
      }
    ]
  }
}
```

## MapDetails

Key components in a `map.json`.

| Property | Type | Required | Description |
|---|---|---|---|
| `$schema` | String  | true | The schema version for the map definition. |
| `basemap` | [BaseMap](#basemap)  | false | Configuration for base map settings such as controls, background color, and theme. |
| `dataSources` | [DataSource[]](#datasource)  | false | Array of data sources for the map, which can include workspace items (Lakehouse, KQLDatabase, Ontology) or connections. |
| `iconSources` | [IconSource[]](#iconsource)  | false | Array of icon sources for the map. |
| `layerSources` | [LayerSource[]](#layersource)  | false | Array of layer sources for the map. |
| `layerSettings` | [LayerSetting[]](#layersetting)  | false | Array of layer settings for the map. |

The data source items cannot be deleted if the Map still exists.

### BaseMap

The BaseMap properties in a Microsoft Fabric Map item definition configure the visual and interactive aspects of the map. The `options` property allows customization of map behavior, such as center position, zoom level, pitch, bearing, style, and style overrides. The `controls` property specifies which interactive elements are visible to users. The `backgroundColor` property sets the map's background color, enhancing visual clarity or thematic alignment. The deprecated `theme` property defines the overall aesthetic style of the map.

| Property | Type | Required | Description |
|---|---|---|---|
| `options` | [BaseMapOptions](#basemapoptions)  | false | Options for the map view and style configuration. |
| `controls` | [Controls](#controls)  | false | Map control settings. |
| `backgroundColor` | String  | false | Background color of the map as a CSS color string, such as `#FFFFFF`, `rgb(255, 255, 255)`, `rgba(255, 255, 255, 0.5)`, `hsl(0, 0%, 100%)`, or a named color. |
| `theme` | [Theme (Enum)](#theme-enum)  | false | **Deprecated.** Theme for the map. This property is retained for backward compatibility. |

#### BaseMapOptions

The BaseMapOptions object configures the map view and rendering behavior.

| Property | Type | Required | Description |
|---|---|---|---|
| `center` | Double[]  | false | Exactly two numbers in `[longitude, latitude]` order. Longitude ranges from -180 to 180, and latitude ranges from -85.05112878 to 85.05112878. The default is `[0, 0]`. |
| `zoom` | Double  | false | The zoom level of the map view, from 0 through 24. The default is 1. |
| `pitch` | Double  | false | The pitch (tilt) of the map in degrees from 0 through 60, where 0 is looking straight down on the map. The default is 0. |
| `bearing` | Double  | false | The bearing of the map in degrees clockwise from north. For example, 0, 90, 180, and 270 place north, east, south, and west at the top of the map, respectively. The default is 0. |
| `style` | String  | false | The [supported Azure Maps style](https://learn.microsoft.com/azure/azure-maps/supported-map-styles) used to render the map. The default is `road`. |
| `showLabels` | Boolean  | false | Specifies whether the map displays labels. The default is `true`. |
| `language` | String  | false | A [supported Azure Maps language code](https://learn.microsoft.com/azure/azure-maps/supported-languages) for map labels. If set to `auto`, the browser's preferred language is used. |
| `renderWorldCopies` | Boolean  | false | Specifies whether multiple copies of the world are rendered when zoomed out. The default is `true`. |
| `styleOverrides` | [StyleOverrides](#styleoverrides)  | false | Override the default styles for map elements. |
| `view` | String  | false | A [supported Azure Maps view](https://learn.microsoft.com/azure/azure-maps/supported-languages#azure-maps-supported-views) used to render geopolitically disputed regions for a country or region. If omitted, the unified view is used. |

#### StyleOverrides

The StyleOverrides object allows customization of map element visibility.

| Property | Type | Required | Description |
|---|---|---|---|
| `countryRegion` | [BorderedMapElementStyles](#borderedmapelementstyles)  | false | Country or region border visibility settings. |
| `adminDistrict` | [BorderedMapElementStyles](#borderedmapelementstyles)  | false | First administrative level (state/province) border visibility settings. |
| `adminDistrict2` | [BorderedMapElementStyles](#borderedmapelementstyles)  | false | Second administrative level (county) border visibility settings. |
| `roadDetails` | [MapElementStyles](#mapelementstyles)  | false | Street blocks visibility settings. |
| `buildingFootprint` | [MapElementStyles](#mapelementstyles)  | false | Building footprints visibility settings. |

##### BorderedMapElementStyles

Visibility settings for bordered map elements such as country/region and administrative district boundaries.

| Property | Type | Required | Description |
|---|---|---|---|
| `borderVisible` | Boolean  | false | Specifies the visibility of the border. The default is `true`. |

##### MapElementStyles

Visibility settings for map elements such as road details and building footprints.

| Property | Type | Required | Description |
|---|---|---|---|
| `visible` | Boolean  | false | Specifies the visibility of the element. The default is `true`. |

#### Controls

The Controls object in a Microsoft Fabric Map item definition specifies the interactive elements available on the map interface. These include options such as zoom, pitch, compass, scale, traffic, and style, allowing users to navigate and interact with the map more effectively. Each control enhances usability by providing intuitive ways to explore spatial data.

| Property | Type | Required | Description |
|---|---|---|---|
| `zoom` | Boolean  | false | Enables the zoom control. The default is `true`. |
| `pitch` | Boolean  | false | Enables the pitch control. The default is `true`. |
| `compass` | Boolean  | false | Enables the compass control. The default is `true`. |
| `scale` | Boolean  | false | Enables the scale control. The default is `true`. |
| `traffic` | Boolean  | false | Enables the traffic control. The default is `true`. |
| `style` | Boolean  | false | Enables the style control. The default is `true`. |

#### Theme (Enum)

The Theme enum defines the string values available to configure the overall base map style.

> [!IMPORTANT]
> The `theme` property is deprecated and is retained only for backward compatibility.

| Name | Description |
|------|-------------|
| default | Default theme. |
| classic | Classic theme. |
| innovate | Innovate theme. |
| storm | Storm theme. |
| temperature | Temperature theme. |
| colorBlindSafe | Color blind safe theme. |

### DataSource

The `dataSources` array in a Microsoft Fabric Map item definition specifies the data inputs used to render the map. Each data source can be either a workspace item (Lakehouse, KQLDatabase, Ontology, etc.) or a Connection. These sources feed into the map layers, enabling dynamic visualization and interaction based on structured datasets.

Starting with schema version `2.1.0`, data sources should be expressed using the `datasourceId` + `item` / `connection` reference format described below. The legacy `itemType` + `workspaceId`/`itemId` (or `connectionId`) format is still accepted but is deprecated. The new format also enables [variable library references](https://developer.microsoft.com/json-schemas/fabric/common/variableReference/1.0.0/schema.json#/definitions/SchemaTypedVariableReference) for parameterizing items and connections across environments.

Each `dataSources` entry must use exactly one of the formats described in this section. Do not combine the `item`, `connection`, and `itemType` properties in the same entry.

#### Workspace Item DataSource (recommended)

A workspace item data source references a Fabric item such as a Lakehouse, KQLDatabase, or Ontology, using an `item` reference.

| Property | Type | Required | Description |
|---|---|---|---|
| `datasourceId` | String  | true | The unique identifier of this data source within the item definition. Used to reference the data source from other parts of the definition, such as `layerSources`. The value does not need to be a UUID, but it must be unique across all `dataSources` entries. |
| `item` | [ItemReferenceOrVar](https://developer.microsoft.com/json-schemas/fabric/common/itemReference/1.0.0/schema.json)  | true | The item reference. Can be an explicit workspace/item pair or a [variable library reference](https://developer.microsoft.com/json-schemas/fabric/common/variableReference/1.0.0/schema.json#/definitions/SchemaTypedVariableReference). |

#### Connection DataSource (recommended)

A connection data source references an external connection using a `connection` reference.

| Property | Type | Required | Description |
|---|---|---|---|
| `datasourceId` | String  | true | The unique identifier of this data source within the item definition. The value does not need to be a UUID, but it must be unique across all `dataSources` entries. |
| `connection` | [ConnectionReferenceOrVar](https://developer.microsoft.com/json-schemas/fabric/common/connectionReference/1.0.0/schema.json)  | true | The connection reference. Can be an explicit connection ID or a [variable library reference](https://developer.microsoft.com/json-schemas/fabric/common/variableReference/1.0.0/schema.json#/definitions/SchemaTypedVariableReference). |

#### Workspace Item DataSource (deprecated)

> [!NOTE]
> This format is deprecated. Use the [recommended `datasourceId` + `item` format](#workspace-item-datasource-recommended) instead.

| Property | Type | Required | Description |
|---|---|---|---|
| `itemType` | String  | true | The type of the data source item (e.g., "Lakehouse", "KQLDatabase", "Ontology"). |
| `workspaceId` | Guid  | true | The workspace ID of the item. |
| `itemId` | Guid  | true | The item ID. |

#### Connection DataSource (deprecated)

> [!NOTE]
> This format is deprecated. Use the [recommended `datasourceId` + `connection` format](#connection-datasource-recommended) instead.

| Property | Type | Required | Description |
|---|---|---|---|
| `itemType` | String  | true | Must be "Connection". |
| `connectionId` | Guid  | true | The connection ID. |

### IconSource

The IconSource object defines custom icons that can be used for marker layers.

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the icon source. |
| `name` | String  | true | Name of the icon source. |
| `type` | String  | true | Icon file type. Supported values are `svg`, `png`, `jpg`, and `unknown`. |
| `relativePath` | String  | true | Relative path to the icon source. |
| `datasourceId` | String  | false | ID of the data source for this icon source. Required when the icon source references an entry in `dataSources`; otherwise, omit it. |
| `itemId` | Guid  | false | ID of the data source item for this icon source. **Deprecated:** Use `datasourceId` instead. |

### LayerSource

The LayerSource object in a Microsoft Fabric Map item definition defines the source data for a specific layer, enabling the rendering of visual elements such as bubbles, lines, and polygons. This object works in conjunction with layer settings to control how each layer appears and behaves on the map.

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | String  | true | Unique identifier for the layer source. Does not need to be a UUID, but must be unique across all `layerSources` entries. |
| `name` | String  | true | Name of the layer source. |
| `type` | String  | true | Type of the layer source. See [Layer source types](#layer-source-types) for the currently supported values. |
| `options` | [LayerSourceOptions](#layersourceoptions)  | false | Options for the layer source including clustering configuration. |
| `datasourceId` | String  | false | ID of the data source for this layer. Required when the layer source references an entry in `dataSources`; otherwise, omit it. |
| `itemId` | Guid  | false | ID of the data source item for this layer. **Deprecated:** Use `datasourceId` instead. |
| `relativePath` | String  | false | Relative path to the data source. |
| `ontologyEntityId` | String  | false | ID of the ontology entity. |
| `refreshIntervalMs` | Integer  | false | Refresh interval in milliseconds. |
| `connectionId` | Guid  | false | ID of the connection for external data sources. **Deprecated:** Use `datasourceId` instead. |
| `connectionResourceId` | String  | false | Identifier of a resource provided by the connection (e.g., layer name, asset name). |

#### Layer source types

The following values identify where a layer's data comes from or its source format. They are distinct from `layerSettings[].options.type`, which identifies the rendering category.

| Value | Description |
|---|---|
| `geojson` | GeoJSON data from a Lakehouse file. |
| `pmtiles` | A PMTiles archive containing vector or raster tiles. |
| `cog` | A Cloud Optimized GeoTIFF raster source. |
| `kusto` | Data returned by a query against a KQL database. |
| `ontology` | Data from an Ontology entity. |
| `connection` | Data from an external service accessed through a connection. Depending on the protocol, it can supply vector features or raster imagery. |
| `unknown` | A source whose type has not been identified. This value does not identify a renderable data format. |

#### LayerSourceOptions

The LayerSourceOptions object configures clustering behavior for point data.

| Property | Type | Required | Description |
|---|---|---|---|
| `cluster` | Boolean  | false | Enable clustering of point features. |
| `clusterProperties` | [ClusterProperties](#clusterproperties)  | false | Defines custom properties calculated using expressions against all points within each cluster. |
| `clusterField` | String  | false | Field name to use for cluster aggregation. |
| `clusterType` | String  | false | Type of cluster aggregation to perform. |
| `featureServiceQuery` | [FeatureServiceQuery](#featureservicequery)  | false | Server-side query settings applied when fetching features from a connection-backed feature service. Applies to vector feature-service layer sources (WFS, OGC API - Features, and Esri Feature Service). |

##### FeatureServiceQuery

The FeatureServiceQuery object captures the server-side request parameters replayed each time features are fetched from a connection-backed feature service. Raster connection sources, such as WMS and WMTS, don't use this object.

| Property | Type | Required | Description |
|---|---|---|---|
| `outputFields` | String[]  | false | The subset of property names to return on each feature. When omitted or empty, the server default (all properties) is used. |
| `filter` | String  | false | A server-side filter applied at fetch time, expressed in the wire format the layer source's protocol uses natively: FES 2.0 XML for WFS, CQL2 text for OGC API - Features, and an SQL `WHERE` clause for Esri Feature Service. When omitted, the server returns the full collection. |

##### ClusterProperties

The ClusterProperties object is a key-value map where each key is a custom property name and the value is an [AggregateExpression](#aggregateexpression) that defines how to calculate that property across all points within a cluster.

| Property | Type | Required | Description |
|---|---|---|---|
| `{propertyName}` | [AggregateExpression](#aggregateexpression)  | false | A named aggregate expression. The key is the resulting property name on each cluster point. |

##### AggregateExpression

An aggregate expression defines a calculation processed over a set of data points within a cluster. It is represented as an array with the following structure:

`[operator, initialValue, mapExpression]`

| Element | Type | Required | Description |
|---|---|---|---|
| `operator` | String  | true | An expression function applied against all values calculated by the `mapExpression` for each point in the cluster. Supported operators for numbers: `+`, `*`, `max`, `min`. Supported operators for Booleans: `all`, `any`. |
| `initialValue` | Boolean or Double  | false | An optional initial value against which the first calculated value is aggregated. Use a Boolean for Boolean operators or a number for numeric operators. |
| `mapExpression` | [StyleExpression](#styleexpression)  | true | An expression applied against each point in the data set (e.g., `["get", "fieldName"]`). |

### LayerSetting

The LayerSetting object in a Microsoft Fabric Map item definition controls how each map layer is rendered and behaves. It includes configuration options for visual properties such as color, visibility, geometry type, and data-driven styling—whether the layer appears as bubbles, heatmaps, markers, lines, or polygons. These settings allow for precise customization of how data is visually represented on the map, enhancing clarity and user interaction.

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the layer setting. |
| `name` | String  | true | Name of the layer setting. |
| `sourceId` | String  | true | ID of the associated layer source. Must match the `id` of an entry in the `layerSources` array. |
| `sourceLayerId` | String  | false | ID of the specific layer within the source. |
| `options` | [LayerSettingOptions](#layersettingoptions)  | false | Options for the layer rendering. |
| `latitudeColumnName` | String  | false | Name of the latitude column. |
| `longitudeColumnName` | String  | false | Name of the longitude column. |
| `geometryColumnName` | String  | false | Name of the geometry column. |
| `filters` | [Filter[]](#filter)  | false | Array of data filters to apply to the layer. |

#### LayerSettingOptions

The LayerSettingOptions object provides comprehensive styling configuration for map layers.

| Property | Type | Required | Description |
|---|---|---|---|
| `type` | String  | false | Rendering category: `vector` for feature-based layers or vector tiles, and `raster` for imagery or raster tiles. This applies to connection-backed and non-connection-backed layers; it is not conditional on `sourceLayer` being `connection`. |
| `visible` | Boolean  | false | Specifies if the layer is visible. |
| `minZoom` | Integer  | false | Minimum zoom level to render the layer (inclusive). |
| `maxZoom` | Integer  | false | Maximum zoom level to render the layer (exclusive). |
| `color` | String  | false | Base color for the layer. |
| `sourceLayer` | String  | false | Required for vector tile sources to identify which layer to render. |
| `enablePopups` | Boolean  | false | Show popups when shapes are clicked. |
| `heatmapWeight` | String  | false | Name of the numeric property used to derive the per-feature heatmap weight. When set, the Map stores the corresponding expression in `heatmapOptions.weight`. Use `heatmapOptions.intensity` to control the global heatmap intensity. |
| `allowExtrusions` | Boolean  | false | Render polygons with height property as 3D extrusions. |
| `pointLayerType` | String  | false | Type of point layer: "bubble", "heatmap", or "marker". |
| `bubbleOptions` | [BubbleOptions](#bubbleoptions)  | false | Styling options for bubble/point geometries. |
| `heatmapOptions` | [HeatmapOptions](#heatmapoptions)  | false | Styling options for heatmap layers. |
| `markerOptions` | [MarkerOptions](#markeroptions)  | false | Styling options for marker layers. |
| `lineOptions` | [LineOptions](#lineoptions)  | false | Styling options for line geometries. |
| `polygonOptions` | [PolygonOptions](#polygonoptions)  | false | Styling options for polygon fill. |
| `polygonExtrusionOptions` | [PolygonExtrusionOptions](#polygonextrusionoptions)  | false | Styling options for extruded polygons (3D). |
| `dataLabelOptions` | [DataLabelOptions](#datalabeloptions)  | false | Configuration for data labels displayed on features. |
| `dataLabelKeys` | String[]  | false | Property names to display as data labels. |
| `tooltipKeys` | String[]  | false | Property names to display in tooltips. |
| `opacity` | Double  | false | Opacity value between 0 and 1. |

#### BubbleOptions

Styling options for bubble/point geometries.

| Property | Type | Required | Description |
|---|---|---|---|
| `color` | [ColorDefinition](#colordefinition)  | false | The color to fill the circle symbol with. Supports data-driven expressions. |
| `radius` | Double  | false | The radius of the circle symbols in pixels. Must be >= 0. |
| `strokeColor` | [ColorDefinition](#colordefinition)  | false | The color of the circles' outlines. |
| `strokeWidth` | Integer  | false | The width of the circles' outlines in pixels. |
| `opacity` | Double  | false | Opacity value between 0 and 1. |
| `sizeType` | String  | false | Bubble size type: "fixed" or "data-driven". |
| `fixedSize` | Integer  | false | Fixed size for bubbles when sizeType is "fixed" (1-50). |
| `sizeProperty` | String  | false | Property name for data-driven bubble sizes. |
| `clusterRadius` | Integer  | false | Radius of each cluster in pixels. |
| `enableSeriesGroup` | Boolean  | false | Enable grouping by series for color differentiation. |
| `seriesGroup` | String  | false | Property key to use for series grouping. |
| `seriesGroupType` | String  | false | How values are grouped for data-driven color. Supported values: `category` and `range`. The default is `category`. |
| `seriesGroupRange` | String  | false | How a range series group is rendered. Supported values: `gradient` and `step`. Applies when `seriesGroupType` is `range`. |
| `paletteId` | String  | false | ID of the color palette used for category colors. Applies when `seriesGroupType` is `category`. |
| `gradientId` | String  | false | ID of the predefined color gradient. Applies when `seriesGroupRange` is `gradient`. |
| `stepId` | String  | false | ID of the predefined stepped color palette. Applies when `seriesGroupRange` is `step`. |
| `customColors` | [CustomColors](#customcolors)  | false | Custom colors keyed by series value, overriding `paletteId`. |
| `customGradientColors` | String[]  | false | Custom CSS color strings that define a range gradient, overriding `gradientId`. |
| `customStepColors` | [StepColor[]](#stepcolor)  | false | Custom colors for stepped numeric ranges, overriding `stepId`. |

#### HeatmapOptions

Styling options for heatmap layers.

| Property | Type | Required | Description |
|---|---|---|---|
| `intensity` | Integer  | false | Global heatmap intensity. Higher values increase the visual weight of each point. |
| `opacity` | Double  | false | Opacity value between 0 and 1. |
| `radius` | Integer  | false | Radius in pixels used to render data points. Must be >= 1. |
| `weight` | Double or [StyleExpression](#styleexpression)  | false | How much each individual data point contributes to the heatmap. Either a fixed number greater than 0, or a style expression that derives the weight from a feature property. Set together with the layer's `heatmapWeight` property. |
| `color` | [ColorDefinition](#colordefinition)  | false | The color gradient used to render heatmap density, normally an expression evaluated over `["heatmap-density"]`. |

#### MarkerOptions

Styling options for marker layers.

| Property | Type | Required | Description |
|---|---|---|---|
| `enableSeriesGroup` | Boolean  | false | Enable grouping by series for color differentiation. |
| `seriesGroup` | String  | false | Property key to use for series grouping. |
| `seriesGroupType` | String  | false | How values are grouped for data-driven color. Supported values: `category` and `range`. The default is `category`. |
| `seriesGroupRange` | String  | false | How a range series group is rendered. Supported values: `gradient` and `step`. Applies when `seriesGroupType` is `range`. |
| `paletteId` | String  | false | ID of the color palette used for category colors. Applies when `seriesGroupType` is `category`. |
| `gradientId` | String  | false | ID of the predefined color gradient. Applies when `seriesGroupRange` is `gradient`. |
| `stepId` | String  | false | ID of the predefined stepped color palette. Applies when `seriesGroupRange` is `step`. |
| `customColors` | [CustomColors](#customcolors)  | false | Custom colors keyed by series value, overriding `paletteId`. |
| `customGradientColors` | String[]  | false | Custom CSS color strings that define a range gradient, overriding `gradientId`. |
| `customStepColors` | [StepColor[]](#stepcolor)  | false | Custom colors for stepped numeric ranges, overriding `stepId`. |
| `fillColor` | [ColorDefinition](#colordefinition)  | false | The color to fill the marker with. |
| `strokeColor` | [ColorDefinition](#colordefinition)  | false | The color of the markers' outlines. |
| `strokeWidth` | Integer  | false | The width of the markers' outlines in pixels. |
| `size` | Integer  | false | The size of the markers in pixels. |
| `clusterSize` | Integer  | false | The size of the clustered markers in pixels. |
| `icon` | String  | false | Icon name to use for the marker. |
| `rotationType` | String  | false | Whether marker rotation is fixed or data-driven. Supported values: `fixed` and `data-driven`. The default is `fixed`. |
| `rotationProperty` | String  | false | Name of the numeric property used for marker rotation. Applies when `rotationType` is `data-driven`. |
| `iconOptions` | [IconOptions](#iconoptions)  | false | Options used to customize the icons of the markers. |

##### IconOptions

Options used to customize the rendering behavior of marker icons.

| Property | Type | Required | Description |
|---|---|---|---|
| `image` | String or [StyleExpression](#styleexpression)  | false | The image in the map's image sprite used to draw the icon. Either a fixed image name, or a style expression that evaluates to an image name. |
| `anchor` | String  | false | Specifies which part of the icon is placed closest to the anchor position. Supported values: "center", "left", "right", "top", "bottom", "top-left", "top-right", "bottom-left", "bottom-right". |
| `opacity` | Double  | false | A number between 0 and 1 that indicates the opacity at which the icon will be drawn. |
| `rotation` | Double  | false | The amount to rotate the icon clockwise in degrees. |
| `allowOverlap` | Boolean  | false | Specifies if the symbol icon can overlay other symbols on the map. |
| `rotationAlignment` | String  | false | Determines the rotation behavior of icons. Supported values: "auto", "map", "viewport". |
| `pitchAlignment` | String  | false | Specifies the orientation of the icon when the map is pitched. Supported values: "auto", "map", "viewport". |

#### LineOptions

Styling options for line geometries.

| Property | Type | Required | Description |
|---|---|---|---|
| `strokeColor` | [ColorDefinition](#colordefinition)  | false | The color of the line. Supports data-driven expressions. |
| `strokeWidth` | Integer  | false | The width of the line in pixels. Must be >= 0. |
| `strokeOpacity` | Double  | false | Opacity value between 0 and 1. |
| `enableSeriesGroup` | Boolean  | false | Enable grouping by series for color differentiation. |
| `seriesGroup` | String  | false | Property key to use for series grouping. |
| `seriesGroupType` | String  | false | How values are grouped for data-driven color. Supported values: `category` and `range`. The default is `category`. |
| `seriesGroupRange` | String  | false | How a range series group is rendered. Supported values: `gradient` and `step`. Applies when `seriesGroupType` is `range`. |
| `paletteId` | String  | false | ID of the color palette used for category colors. Applies when `seriesGroupType` is `category`. |
| `gradientId` | String  | false | ID of the predefined color gradient. Applies when `seriesGroupRange` is `gradient`. |
| `stepId` | String  | false | ID of the predefined stepped color palette. Applies when `seriesGroupRange` is `step`. |
| `customColors` | [CustomColors](#customcolors)  | false | Custom colors keyed by series value, overriding `paletteId`. |
| `customGradientColors` | String[]  | false | Custom CSS color strings that define a range gradient, overriding `gradientId`. |
| `customStepColors` | [StepColor[]](#stepcolor)  | false | Custom colors for stepped numeric ranges, overriding `stepId`. |

#### PolygonOptions

Styling options for polygon fill.

| Property | Type | Required | Description |
|---|---|---|---|
| `fillColor` | [ColorDefinition](#colordefinition)  | false | The color to fill the polygons with. Supports data-driven expressions. |
| `fillOpacity` | Double  | false | Opacity value between 0 and 1. |
| `enableSeriesGroup` | Boolean  | false | Enable grouping by series for color differentiation. |
| `seriesGroup` | String  | false | Property key to use for series grouping. |
| `seriesGroupType` | String  | false | How values are grouped for data-driven color. Supported values: `category` and `range`. The default is `category`. |
| `seriesGroupRange` | String  | false | How a range series group is rendered. Supported values: `gradient` and `step`. Applies when `seriesGroupType` is `range`. |
| `paletteId` | String  | false | ID of the color palette used for category colors. Applies when `seriesGroupType` is `category`. |
| `gradientId` | String  | false | ID of the predefined color gradient. Applies when `seriesGroupRange` is `gradient`. |
| `stepId` | String  | false | ID of the predefined stepped color palette. Applies when `seriesGroupRange` is `step`. |
| `customColors` | [CustomColors](#customcolors)  | false | Custom colors keyed by series value, overriding `paletteId`. |
| `customGradientColors` | String[]  | false | Custom CSS color strings that define a range gradient, overriding `gradientId`. |
| `customStepColors` | [StepColor[]](#stepcolor)  | false | Custom colors for stepped numeric ranges, overriding `stepId`. |

#### PolygonExtrusionOptions

Styling options for extruded polygons (3D).

| Property | Type | Required | Description |
|---|---|---|---|
| `fillColor` | [ColorDefinition](#colordefinition)  | false | The color to fill the polygons with. |
| `fillOpacity` | Double  | false | Opacity value between 0 and 1. |
| `enableSeriesGroup` | Boolean  | false | Enable grouping by series for color differentiation. |
| `seriesGroup` | String  | false | Property key to use for series grouping. |
| `seriesGroupType` | String  | false | How values are grouped for data-driven color. Supported values: `category` and `range`. The default is `category`. |
| `seriesGroupRange` | String  | false | How a range series group is rendered. Supported values: `gradient` and `step`. Applies when `seriesGroupType` is `range`. |
| `paletteId` | String  | false | ID of the color palette used for category colors. Applies when `seriesGroupType` is `category`. |
| `gradientId` | String  | false | ID of the predefined color gradient. Applies when `seriesGroupRange` is `gradient`. |
| `stepId` | String  | false | ID of the predefined stepped color palette. Applies when `seriesGroupRange` is `step`. |
| `customColors` | [CustomColors](#customcolors)  | false | Custom colors keyed by series value, overriding `paletteId`. |
| `customGradientColors` | String[]  | false | Custom CSS color strings that define a range gradient, overriding `gradientId`. |
| `customStepColors` | [StepColor[]](#stepcolor)  | false | Custom colors for stepped numeric ranges, overriding `stepId`. |
| `height` | Double or [StyleExpression](#styleexpression)  | false | The height in meters to extrude this layer. Either a fixed number that must be >= 0, or a style expression that evaluates to a height. |
| `base` | Double  | false | The base height in meters. Must be >= 0 and <= height. |
| `heightProperty` | String  | false | Name of the numeric property that supplies the extrusion height. When set, `height` holds the expression derived from this property. |
| `accurateHeight` | Boolean  | false | When `true`, the property value is used directly as the height in meters. When `false`, a zoom-dependent scaling expression is applied for visual consistency. The default is `false`. |

#### DataLabelOptions

Configuration for data labels displayed on features.

| Property | Type | Required | Description |
|---|---|---|---|
| `enabled` | Boolean  | false | Whether data labels are enabled. |
| `fontWeight` | String  | false | Font weight for data labels. Supported values: `Regular`, `Medium`, and `Bold`. |
| `color` | [ColorDefinition](#colordefinition)  | false | Text color. |
| `size` | Integer  | false | Text size in pixels. |
| `textStrokeColor` | [ColorDefinition](#colordefinition)  | false | Text stroke color. |
| `textStrokeWidth` | Double  | false | Text stroke width in pixels. |
| `allowOverlap` | Boolean  | false | Allow text overlap with other symbols. |
| `anchor` | String  | false | Anchor position of the label text relative to the feature. Supported values: `center`, `top`, `bottom`, `left`, `right`, `top-left`, `top-right`, `bottom-left`, and `bottom-right`. |
| `placement` | String  | false | Placement strategy for the label text. Supported values: `point` and `line-center`. Line-only layers use `line-center`; all others use `point`. |

#### ColorDefinition

The ColorDefinition type represents a color value used in data-driven styling. It can be one of the following:

| Type | Description |
|---|---|
| String | A CSS color string (hex, rgb, rgba, hsl, hsla, or named color). |
| [StyleExpression](#styleexpression) | An expression that evaluates to a color string. |

#### CustomColors

The CustomColors object is a key-value map that assigns an explicit color to individual series values, overriding the palette selected by `paletteId`. Each key is a value of the property named by `seriesGroup`.

| Property | Type | Required | Description |
|---|---|---|---|
| `{seriesValue}` | [ColorDefinition](#colordefinition)  | false | The color applied to features whose `seriesGroup` property equals this key. |

#### StepColor

The StepColor object assigns a color to a numeric value range when `seriesGroupRange` is `step`.

| Property | Type | Required | Description |
|---|---|---|---|
| `min` | Double  | true | Inclusive lower bound of the value range. |
| `color` | String  | true | CSS color string applied to values in this range. |
| `max` | Double  | false | Upper bound of the value range. Used for legend labels. |

#### StyleExpression

A style expression is encoded as a JSON array and derives a value from each feature rather than applying one fixed value to the whole layer. The first element is the expression operator and the remaining elements are its arguments, which can themselves be expressions. Expressions are evaluated while rendering, using feature properties and map state.

Common operators include data accessors such as `get`, conditional operators such as `case` and `match`, and scaling operators such as `interpolate` and `step`.

Return the value of a feature property:

```json
["get", "height"]
```

Choose a color based on the value of a feature property:

```json
["match", ["get", "category"], "A", "#FFC8C7", "#900016"]
```

#### Filter

Filters allow you to limit the data displayed on a layer. Four filter types are supported:

##### Text Filter

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the filter. |
| `type` | String  | true | Must be "text". |
| `field` | String  | true | Name of the feature property to filter on. |
| `locked` | Boolean  | true | When true, prevents viewers from modifying or removing this filter. |
| `value` | String[]  | true | Array of text values to filter by. |

##### Boolean Filter

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the filter. |
| `type` | String  | true | Must be "boolean". |
| `field` | String  | true | Name of the feature property to filter on. |
| `locked` | Boolean  | true | When true, prevents viewers from modifying or removing this filter. |
| `value` | Boolean  | true | The boolean value to filter by. |

##### Number Filter

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the filter. |
| `type` | String  | true | Must be "number". |
| `field` | String  | true | Name of the feature property to filter on. |
| `locked` | Boolean  | true | When true, prevents viewers from modifying or removing this filter. |
| `min` | Double  | true | Minimum value (inclusive). |
| `max` | Double  | true | Maximum value (inclusive). |

##### DateTime Filter

| Property | Type | Required | Description |
|---|---|---|---|
| `id` | Guid  | true | Unique identifier for the filter. |
| `type` | String  | true | Must be "datetime". |
| `field` | String  | true | Name of the feature property to filter on. |
| `locked` | Boolean  | true | When true, prevents viewers from modifying or removing this filter. |
| `start` | String  | true | Start of the time range (ISO 8601 format). |
| `end` | String  | true | End of the time range (ISO 8601 format). |

### MapDetails example
  
```json
{
  "$schema": "https://developer.microsoft.com/json-schemas/fabric/item/map/definition/2.1.0/schema.json",
  "basemap": {
    "options": {
      "style": "grayscale_dark",
      "styleOverrides": {
        "adminDistrict2": {
          "borderVisible": false
        }
      }
    }
  },
  "dataSources": [
    {
      "datasourceId": "b1d6e0f2-3a4c-4e5f-8a9b-0c1d2e3f4a5b",
      "item": {
        "workspaceId": "c52496b6-06a6-4eae-b646-315542550a85",
        "itemId": "0ecbaa80-a73e-4b30-a3f4-e41c2086d54f"
      }
    },
    {
      "datasourceId": "c2e7f1a3-4b5d-4f6a-9b0c-1d2e3f4a5b6c",
      "item": {
        "workspaceId": "00000000-0000-0000-0000-000000000000",
        "itemId": "769b5c3a-a9fb-977b-4752-029cce7956a8"
      }
    },
    {
      "datasourceId": "d3f8a2b4-5c6e-4a7b-8c1d-2e3f4a5b6c7d",
      "connection": {
        "connectionId": "cd99f379-110f-4717-803c-90fb4bbd0b4e"
      }
    },
    {
      "datasourceId": "e4a9b3c5-6d7f-4b8c-9d2e-3f4a5b6c7d8e",
      "item": "$(/**/Variables_1/item)"
    },
    {
      "datasourceId": "f5b0c4d6-7e8a-4c9d-ae3f-4a5b6c7d8e9f",
      "connection": "$(/**/Variables_1/conn)"
    }
  ],
  "iconSources": [
    {
      "id": "b1e9c4d2-7a3f-4c8e-9d21-5f6a8b3c2e10",
      "name": "customMarker",
      "type": "png",
      "datasourceId": "b1d6e0f2-3a4c-4e5f-8a9b-0c1d2e3f4a5b",
      "relativePath": "Files/icons/customMarker.png"
    }
  ],
  "layerSources": [
    {
      "id": "14a9b3c5-6d7f-4b8c-9d2e-3f4a5b6c7d8e",
      "name": "counties",
      "type": "geojson",
      "datasourceId": "e4a9b3c5-6d7f-4b8c-9d2e-3f4a5b6c7d8e",
      "relativePath": "Files/counties.geojson",
      "refreshIntervalMs": 0
    },
    {
      "id": "f76742cf-c0bd-4440-a03d-9af71fa633ab",
      "name": "counties",
      "type": "geojson",
      "datasourceId": "b1d6e0f2-3a4c-4e5f-8a9b-0c1d2e3f4a5b",
      "relativePath": "Files/counties.geojson",
      "refreshIntervalMs": 0
    },
    {
      "id": "e7704b59-8549-48c8-9cf7-4da2143ede54",
      "name": "get_airports",
      "type": "kusto",
      "datasourceId": "c2e7f1a3-4b5d-4f6a-9b0c-1d2e3f4a5b6c",
      "refreshIntervalMs": 0
    },
    {
      "id": "1f377cac-c3e5-4ac7-8c7e-48826bed3be2",
      "name": "Basemap High DPI",
      "type": "connection",
      "datasourceId": "f5b0c4d6-7e8a-4c9d-ae3f-4a5b6c7d8e9f",
      "refreshIntervalMs": 0,
      "connectionResourceId": "bmaphidpi"
    },
    {
      "id": "2f377cac-c3e5-4ac7-8c7e-48826bed3be2",
      "name": "Basemap High DPI",
      "type": "connection",
      "datasourceId": "d3f8a2b4-5c6e-4a7b-8c1d-2e3f4a5b6c7d",
      "refreshIntervalMs": 0,
      "connectionResourceId": "bmaphidpi"
    }
  ],
  "layerSettings": [
    {
      "id": "a61cd51f-64b4-4c2d-93c9-23151adf712b",
      "name": "counties-var",
      "sourceId": "14a9b3c5-6d7f-4b8c-9d2e-3f4a5b6c7d8e",
      "options": {
        "color": "#637CEF",
        "type": "vector",
        "visible": true
      }
    },
    {
      "id": "461cd51f-64b4-4c2d-93c9-23151adf712b",
      "name": "counties",
      "sourceId": "f76742cf-c0bd-4440-a03d-9af71fa633ab",
      "options": {
        "color": "#637CEF",
        "type": "vector",
        "visible": true
      }
    },
    {
      "id": "f246a967-0370-413e-8539-d2efb3f8ed10",
      "name": "get_airports",
      "sourceId": "e7704b59-8549-48c8-9cf7-4da2143ede54",
      "options": {
        "color": "#AE8C00",
        "type": "vector",
        "visible": true
      },
      "latitudeColumnName": "lat",
      "longitudeColumnName": "long"
    },
    {
      "id": "aacac336-7bd0-4deb-9f4d-000bad6f6068",
      "name": "Basemap High DPI",
      "sourceId": "1f377cac-c3e5-4ac7-8c7e-48826bed3be2",
      "sourceLayerId": "connection",
      "options": {
        "type": "raster",
        "visible": true,
        "sourceLayer": "connection"
      }
    },
    {
      "id": "dacac336-7bd0-4deb-9f4d-000bad6f6068",
      "name": "Basemap High DPI",
      "sourceId": "2f377cac-c3e5-4ac7-8c7e-48826bed3be2",
      "sourceLayerId": "connection",
      "options": {
        "type": "raster",
        "visible": true,
        "sourceLayer": "connection"
      }
    }
  ]
}
```

## queries directory: LayerSourceKql file

The LayerSourceKql file name is `layerSource-<layerSourceId>.kql`, where `<layerSourceId>` matches the corresponding layer source identifier in `map.json`. Each .kql file contains a Kusto query that determines which data is fetched and rendered on the map for the layer source it is associated with.

### LayerSourceKql file example:

```kql
tab1
| where Column9 > 0 and Column9 < 200
```

