using 'main.bicep'

// export SEARCH_SERVICE=<your search service name>
// export STORAGE_ACCOUNT_ID=<resource id of the storage account holding the documents>
// export OPENAI_ENDPOINT=<https://<name>.openai.azure.com>
param searchServiceName = readEnvironmentVariable('SEARCH_SERVICE')
param storageAccountResourceId = readEnvironmentVariable('STORAGE_ACCOUNT_ID')
param openAIEndpoint = readEnvironmentVariable('OPENAI_ENDPOINT')
