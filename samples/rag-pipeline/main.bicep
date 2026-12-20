targetScope = 'local'

@description('Name of the Azure AI Search service to manage.')
param searchServiceName string

@description('Resource ID of the storage account holding the source documents. The search service identity needs Storage Blob Data Reader on it.')
param storageAccountResourceId string

@description('Blob container holding the source documents.')
param containerName string = 'documents'

@description('Endpoint of the Azure OpenAI resource used for embeddings, e.g. https://my-aoai.openai.azure.com. The search service identity needs Cognitive Services OpenAI User on it.')
param openAIEndpoint string

@description('Name of the Azure OpenAI embedding deployment.')
param embeddingDeployment string = 'text-embedding-3-small'

@description('Underlying model, independent of the deployment name. Match embeddingDimensions to the deployed model.')
@allowed([
  'text-embedding-ada-002'
  'text-embedding-3-small'
  'text-embedding-3-large'
])
param embeddingModel string = 'text-embedding-3-small'

@description('Dimensions produced by the embedding model.')
param embeddingDimensions int = 1536

extension azureaisearch with {
  serviceName: searchServiceName
}

var prefix = 'docs'

resource dataSource 'DataSource' = {
  name: '${prefix}-blob'
  type: 'azureblob'
  // A ResourceId connection string authenticates with the search service's managed identity, so it holds no secret.
  #disable-next-line use-secure-value-for-secure-inputs
  connectionString: 'ResourceId=${storageAccountResourceId};'
  container: {
    name: containerName
  }
  dataDeletionDetectionPolicy: {
    type: 'NativeBlobSoftDelete'
  }
}

resource index 'Index' = {
  name: '${prefix}-chunks'
  fields: [
    {
      name: 'chunkId'
      type: 'Edm.String'
      key: true
      analyzer: 'keyword'
      searchable: true
    }
    {
      name: 'parentId'
      type: 'Edm.String'
      filterable: true
    }
    {
      name: 'title'
      type: 'Edm.String'
      searchable: true
    }
    {
      name: 'chunk'
      type: 'Edm.String'
      searchable: true
    }
    {
      name: 'vector'
      type: 'Collection(Edm.Single)'
      searchable: true
      dimensions: embeddingDimensions
      vectorSearchProfile: 'default'
    }
  ]
  vectorSearch: {
    algorithms: [
      {
        name: 'hnsw'
        kind: 'hnsw'
        hnswParameters: {
          metric: 'cosine'
        }
      }
    ]
    vectorizers: [
      {
        name: 'openai'
        kind: 'azureOpenAI'
        azureOpenAIParameters: {
          resourceUri: openAIEndpoint
          deploymentId: embeddingDeployment
          modelName: embeddingModel
        }
      }
    ]
    profiles: [
      {
        name: 'default'
        algorithm: 'hnsw'
        vectorizer: 'openai'
      }
    ]
  }
  semantic: {
    defaultConfiguration: 'default'
    configurations: [
      {
        name: 'default'
        prioritizedFields: {
          titleField: {
            fieldName: 'title'
          }
          prioritizedContentFields: [
            {
              fieldName: 'chunk'
            }
          ]
        }
      }
    ]
  }
}

resource skillset 'Skillset' = {
  name: '${prefix}-skillset'
  description: 'Chunks documents and embeds each chunk.'
  skills: [
    {
      type: 'SplitSkill'
      name: 'split'
      context: '/document'
      textSplitMode: 'pages'
      maximumPageLength: 2000
      pageOverlapLength: 200
      inputs: [
        {
          name: 'text'
          source: '/document/content'
        }
      ]
      outputs: [
        {
          name: 'textItems'
          targetName: 'pages'
        }
      ]
    }
    {
      type: 'AzureOpenAIEmbeddingSkill'
      name: 'embed'
      context: '/document/pages/*'
      resourceUri: openAIEndpoint
      deploymentId: embeddingDeployment
      modelName: embeddingModel
      dimensions: embeddingDimensions
      inputs: [
        {
          name: 'text'
          source: '/document/pages/*'
        }
      ]
      outputs: [
        {
          name: 'embedding'
          targetName: 'vector'
        }
      ]
    }
  ]
  indexProjections: {
    selectors: [
      {
        targetIndexName: index.name
        parentKeyFieldName: 'parentId'
        sourceContext: '/document/pages/*'
        mappings: [
          {
            name: 'chunk'
            source: '/document/pages/*'
          }
          {
            name: 'vector'
            source: '/document/pages/*/vector'
          }
          {
            name: 'title'
            source: '/document/metadata_storage_name'
          }
        ]
      }
    ]
    parameters: {
      projectionMode: 'skipIndexingParentDocuments'
    }
  }
}

resource indexer 'Indexer' = {
  name: '${prefix}-indexer'
  dataSourceName: dataSource.name
  targetIndexName: index.name
  skillsetName: skillset.name
  schedule: {
    interval: 'PT2H'
  }
  parameters: {
    configuration: {
      dataToExtract: 'contentAndMetadata'
      parsingMode: 'default'
    }
  }
}

output indexName string = index.name
output indexerName string = indexer.name
