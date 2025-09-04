// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.
using System;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Core.TestFramework;
using Azure.ResourceManager.Resources;
using Azure.ResourceManager.Storage.Models;
using NUnit.Framework;

namespace Azure.ResourceManager.Storage.Tests
{
    public class StorageConnectorTests : StorageManagementTestBase
    {
        private ResourceGroupResource _resourceGroup;
        private StorageAccountResource _storageAccount;
        private ConnectorCollection _connectorCollection;
        public StorageConnectorTests(bool async) : base(async, RecordedTestMode.Record)
        {
        }

        [SetUp]
        public async Task CreateStorageAccountAndGetStorageConnector()
        {
            _resourceGroup = await CreateResourceGroupAsync();
            string accountName = await CreateValidAccountNameAsync("teststoragemgmt");
            StorageAccountCollection storageAccountCollection = _resourceGroup.GetStorageAccounts();
            _storageAccount = (await storageAccountCollection.CreateOrUpdateAsync(WaitUntil.Completed, accountName, GetDefaultStorageAccountParameters())).Value;
            _connectorCollection = _storageAccount.GetConnectors();
        }

        [TearDown]
        public async Task ClearStorageAccount()
        {
            if (_resourceGroup != null)
            {
                StorageAccountCollection storageAccountCollection = _resourceGroup.GetStorageAccounts();
                await foreach (StorageAccountResource account in storageAccountCollection.GetAllAsync())
                {
                    await account.DeleteAsync(WaitUntil.Completed);
                }
                _resourceGroup = null;
                _storageAccount = null;
            }
        }

        [Test]
        [RecordedTest]
        public async Task CreateDeleteStorageConnector()
        {
            // create storage connector
            string connectorName = Recording.GenerateAssetName("testconnector");
            ConnectorData data = new ConnectorData(new AzureLocation("eastus"))
            {
                Properties = new ConnectorProperties(DataSourceType.AzureDataShare, new DataShareSource(new DataShareConnection(new Uri("azds://eastus:datashare1:12345678-1234-1234-1234-123456789123")), new ManagedIdentityAuthProperties
                {
                    IdentityResourceId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/testrg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/testIdentity",
                }))
                {
                    State = ConnectorState.Active,
                    Description = "Example connector",
                },
            };
            ArmOperation<ConnectorResource> connector = await _connectorCollection.CreateOrUpdateAsync(WaitUntil.Completed, connectorName, data);
            ConnectorResource connector1 = connector.Value;
            Assert.IsNotNull(connector1);
            Assert.AreEqual(connector1.Id.Name, connectorName);
            Assert.AreEqual(connector1.Data.Properties.State, ConnectorState.Active);

            // validate if created successfully
            ConnectorResource connector2 = await _connectorCollection.GetAsync(connectorName);
            AssertStorageConnectorEqual(connector1, connector2);
            Assert.IsTrue(await _connectorCollection.ExistsAsync(connectorName));
            Assert.AreEqual(connector1.Data.Properties.State, ConnectorState.Active);

            // delete storage connector
            ArmOperation storageConnectorDeleteOperation = await connector1.DeleteAsync(WaitUntil.Completed);
            await storageConnectorDeleteOperation.WaitForCompletionResponseAsync();

            // validate if deleted successfully
            var exception = Assert.ThrowsAsync<RequestFailedException>(async () => { await _connectorCollection.GetAsync(connectorName); });
            Assert.AreEqual(404, exception.Status);
            Assert.IsFalse(await _connectorCollection.ExistsAsync(connectorName));
        }
    }
}
