# Azure Monitor health models

The Monitor toolset's health model commands: `inspect` reads what is inside a health model, `build` writes it.

## Language

**Health model**:
An Azure Monitor CloudHealth model (`Microsoft.CloudHealth/healthmodels`): a named container that describes how the health of a system rolls up from its parts.
_Avoid_: Model (alone)

**Resource**:
Anything that lives inside a health model and is created, changed or deleted on its own: an entity, a relationship, a signal definition, an authentication setting or a discovery rule. The health model itself is not one.
_Avoid_: Object, item, child object

**Azure resource**:
A resource in Azure that an entity watches, named by the entity's `azureResourceId`. Always written in full, never shortened to "resource".
_Avoid_: Resource (alone), target

## Relationships

- A **Health model** holds many **Resources**
- An entity **Resource** points at zero or one **Azure resource**
