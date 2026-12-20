using 'main.bicep'

// export SEARCH_SERVICE=<your search service name>
param searchServiceName = readEnvironmentVariable('SEARCH_SERVICE')
param indexVersion = 'v1'
