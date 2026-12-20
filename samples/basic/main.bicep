targetScope = 'local'

@description('Name of the Azure AI Search service to manage.')
param searchServiceName string

@description('Version suffix for the index. Bump it to roll out an incompatible schema change behind the alias.')
param indexVersion string = 'v1'

extension azureaisearch with {
  serviceName: searchServiceName
}

resource synonyms 'SynonymMap' = {
  name: 'hotel-synonyms'
  synonyms: [
    'hotel, motel, inn'
    'wifi, wi-fi, internet'
  ]
}

resource index 'Index' = {
  name: 'hotels-${indexVersion}'
  fields: [
    {
      name: 'id'
      type: 'Edm.String'
      key: true
      filterable: true
    }
    {
      name: 'name'
      type: 'Edm.String'
      searchable: true
      sortable: true
      analyzer: 'en.microsoft'
    }
    {
      name: 'description'
      type: 'Edm.String'
      searchable: true
      analyzer: 'en.microsoft'
      synonymMaps: [
        synonyms.name
      ]
    }
    {
      name: 'tags'
      type: 'Collection(Edm.String)'
      searchable: true
      filterable: true
      facetable: true
    }
    {
      name: 'rating'
      type: 'Edm.Double'
      filterable: true
      sortable: true
      facetable: true
    }
    {
      name: 'address'
      type: 'Edm.ComplexType'
      fields: [
        {
          name: 'city'
          type: 'Edm.String'
          searchable: true
          filterable: true
          facetable: true
        }
        {
          name: 'country'
          type: 'Edm.String'
          filterable: true
          facetable: true
        }
      ]
    }
  ]
  suggesters: [
    {
      name: 'name-suggester'
      sourceFields: [
        'name'
      ]
    }
  ]
  semantic: {
    defaultConfiguration: 'default'
    configurations: [
      {
        name: 'default'
        prioritizedFields: {
          titleField: {
            fieldName: 'name'
          }
          prioritizedContentFields: [
            {
              fieldName: 'description'
            }
          ]
        }
      }
    ]
  }
}

resource alias 'Alias' = {
  name: 'hotels'
  indexes: [
    index.name
  ]
}

output indexName string = index.name
output aliasName string = alias.name
