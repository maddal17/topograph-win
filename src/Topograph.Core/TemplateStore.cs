using System.Text.Json;
using System.Text.Json.Serialization;

namespace Topograph.Core;

public enum DiagramKind
{
    Sequence,
    Er,
    ClassDiagram,
    Component,
    Activity,
    State,
    UseCase,
    Deployment,
    Mindmap,
    Wbs,
    Bpmn,
    Mermaid,
    Whiteboard,
    SqlDdl,
    Dbml,
    Markdown,
    JsonData,
    HttpRequest,
    Custom
}

public static class DiagramKindExtensions
{
    public static string DisplayName(this DiagramKind kind) => kind switch
    {
        DiagramKind.Sequence => "Sequence",
        DiagramKind.Er => "ER Diagram",
        DiagramKind.ClassDiagram => "Class",
        DiagramKind.Component => "Component",
        DiagramKind.Activity => "Activity",
        DiagramKind.State => "State",
        DiagramKind.UseCase => "Use Case",
        DiagramKind.Deployment => "Deployment",
        DiagramKind.Mindmap => "MindMap",
        DiagramKind.Wbs => "WBS",
        DiagramKind.Bpmn => "BPMN 2.0",
        DiagramKind.Mermaid => "Mermaid",
        DiagramKind.Whiteboard => "Whiteboard",
        DiagramKind.SqlDdl => "SQL DDL",
        DiagramKind.Dbml => "DBML",
        DiagramKind.Markdown => "Markdown",
        DiagramKind.JsonData => "JSON / Data",
        DiagramKind.HttpRequest => "HTTP / REST",
        _ => "Custom"
    };

    public static DiagramDocumentMode DocumentMode(this DiagramKind kind) => kind switch
    {
        DiagramKind.Bpmn => DiagramDocumentMode.Bpmn,
        DiagramKind.Mermaid => DiagramDocumentMode.Mermaid,
        DiagramKind.Whiteboard => DiagramDocumentMode.Whiteboard,
        DiagramKind.SqlDdl or DiagramKind.Dbml => DiagramDocumentMode.SqlDdl,
        DiagramKind.Markdown => DiagramDocumentMode.Markdown,
        DiagramKind.JsonData or DiagramKind.HttpRequest => DiagramDocumentMode.JsonData,
        _ => DiagramDocumentMode.PlantUML
    };

    public static string FileExtension(this DiagramKind kind) => kind switch
    {
        DiagramKind.Bpmn => "bpmn",
        DiagramKind.Mermaid => "mmd",
        DiagramKind.Whiteboard => "drawio",
        DiagramKind.SqlDdl => "sql",
        DiagramKind.Dbml => "dbml",
        DiagramKind.Markdown => "md",
        DiagramKind.JsonData => "json",
        DiagramKind.HttpRequest => "http",
        _ => "puml"
    };

    public static string SuggestedFileStem(this DiagramKind kind) => kind switch
    {
        DiagramKind.Sequence => "sequence",
        DiagramKind.Er => "er-diagram",
        DiagramKind.ClassDiagram => "class-diagram",
        DiagramKind.Component => "component-diagram",
        DiagramKind.Activity => "activity-flow",
        DiagramKind.State => "state-machine",
        DiagramKind.UseCase => "use-case",
        DiagramKind.Deployment => "deployment",
        DiagramKind.Mindmap => "mindmap",
        DiagramKind.Wbs => "wbs",
        DiagramKind.Bpmn => "bpmn-process",
        DiagramKind.Mermaid => "flowchart",
        DiagramKind.Whiteboard => "whiteboard",
        DiagramKind.SqlDdl => "schema",
        DiagramKind.Dbml => "schema",
        DiagramKind.Markdown => "document",
        DiagramKind.JsonData => "data",
        DiagramKind.HttpRequest => "requests",
        _ => "diagram"
    };
}

public sealed class DiagramTemplate
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DiagramKind Kind { get; set; } = DiagramKind.Custom;
    public string Code { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }

    public DiagramTemplate() { }

    public DiagramTemplate(string id, string name, DiagramKind kind, string code, bool isBuiltIn = false)
    {
        Id = id;
        Name = name;
        Kind = kind;
        Code = code;
        IsBuiltIn = isBuiltIn;
    }
}

public sealed class TemplateStore
{
    public sealed class BuiltInOverride
    {
        public string Name { get; set; } = string.Empty;
        public DiagramKind Kind { get; set; }
        public string Code { get; set; } = string.Empty;
    }

    private sealed class PersistedCatalog
    {
        public Dictionary<string, BuiltInOverride> BuiltInOverrides { get; set; } = new();
        public List<DiagramTemplate> CustomTemplates { get; set; } = [];
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public string StoragePath { get; }

    public TemplateStore(string? storagePath = null)
    {
        if (!string.IsNullOrEmpty(storagePath))
        {
            StoragePath = storagePath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData))
            {
                appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            }
            StoragePath = Path.Combine(appData, "Topograph", "templates.json");
        }
    }

    public const string BlankTemplateCode = "@startuml\n\n@enduml";

    public const string BlankMarkdownTemplateCode = "# Untitled Document\n\nWrite your notes or specification here.\n";

    public const string BlankBpmnTemplateCode = """
<?xml version="1.0" encoding="UTF-8"?>
<bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                  xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                  xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                  xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                  id="Definitions_1"
                  targetNamespace="http://bpmn.io/schema/bpmn">
  <bpmn:process id="Process_1" isExecutable="false">
    <bpmn:startEvent id="StartEvent_1" name="Start" />
  </bpmn:process>
  <bpmndi:BPMNDiagram id="BPMNDiagram_1">
    <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="Process_1">
      <bpmndi:BPMNShape id="_BPMNShape_StartEvent_1" bpmnElement="StartEvent_1">
        <dc:Bounds x="180" y="160" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="186" y="203" width="24" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
    </bpmndi:BPMNPlane>
  </bpmndi:BPMNDiagram>
</bpmn:definitions>
""";

    public static IReadOnlyList<DiagramTemplate> FactoryBuiltIns { get; } =
    [
        new DiagramTemplate("sequence", "Sequence", DiagramKind.Sequence, """
@startuml
title OAuth2 Token Exchange & Session Creation

actor "Client App" as Client
participant "API Gateway" as GW
participant "Auth Service" as Auth
database "Session Store" as Redis

Client -> GW : POST /oauth/token (code, verifier)
activate GW
GW -> Auth : Verify PKCE & Authorization Code
activate Auth
Auth -> Redis : GET auth_code:{code}
Redis --> Auth : user_id, scope
alt Code valid
    Auth -> Redis : SET session:{id} (TTL 3600s)
    Auth --> GW : 200 OK (access_token, refresh_token)
    GW --> Client : 200 OK + Tokens
else Code expired or invalid
    Auth --> GW : 401 Unauthorized
    GW --> Client : 401 Invalid Grant
end
deactivate Auth
deactivate GW
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("er", "ER Diagram", DiagramKind.Er, """
@startuml
title E-Commerce Relational Schema
hide circle
skinparam linetype ortho

entity "users" as users {
  * id : uuid <<PK>>
  --
  * email : varchar(255) <<UK>>
  full_name : varchar(120)
  created_at : timestamptz
}

entity "accounts" as accounts {
  * id : uuid <<PK>>
  --
  * user_id : uuid <<FK>>
  currency : char(3)
  balance_minor : bigint
}

entity "orders" as orders {
  * id : uuid <<PK>>
  --
  * account_id : uuid <<FK>>
  status : varchar(32)
  total_minor : bigint
  created_at : timestamptz
}

entity "order_items" as order_items {
  * id : uuid <<PK>>
  --
  * order_id : uuid <<FK>>
  sku : varchar(64)
  quantity : int
  unit_price_minor : bigint
}

users ||--o{ accounts : owns
accounts ||--o{ orders : places
orders ||--|{ order_items : contains
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("class", "Class", DiagramKind.ClassDiagram, """
@startuml
title Order Aggregate Domain Model

interface OrderRepository {
  +findById(id: UUID): Order
  +save(order: Order): void
}

class Order {
  +id: UUID
  +status: OrderStatus
  +totalAmount: Money
  +confirm(): void
  +cancel(reason: String): void
}

class OrderLine {
  +sku: String
  +quantity: Int
  +unitPrice: Money
}

class Money <<ValueObject>> {
  +amount: Decimal
  +currency: String
}

enum OrderStatus {
  DRAFT
  CONFIRMED
  SHIPPED
  CANCELLED
}

Order *-- "1..*" OrderLine : contains
Order --> OrderStatus
Order ..> Money
OrderRepository ..> Order : manages
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("component", "Component", DiagramKind.Component, """
@startuml
title Event-Driven Order Processing

package "Edge Layer" {
  component "Web & Mobile BFF" as BFF
  component "API Gateway" as Gateway
}

package "Core Services" {
  component "Order Service" as Orders
  component "Payment Service" as Payments
  component "Notification Worker" as Notifier
}

queue "Kafka Event Bus" as Kafka
database "Orders DB" as OrdersDB
database "Ledger DB" as LedgerDB

BFF --> Gateway
Gateway --> Orders : REST / gRPC
Gateway --> Payments : REST / gRPC
Orders --> OrdersDB : Persist state
Payments --> LedgerDB : Double-entry write
Orders ..> Kafka : OrderCreated
Payments ..> Kafka : PaymentSettled
Kafka ..> Notifier : Consume events
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("activity", "Activity", DiagramKind.Activity, """
@startuml
title Production Release Pipeline

start
:Checkout & Build Artifacts;
fork
  :Run Unit & Contract Tests;
fork again
  :Run Security & SAST Scan;
end fork

if (All Checks Green?) then (yes)
  :Publish Container Image;
  :Deploy to Staging;
  if (Canary Metrics Healthy?) then (yes)
    :Promote 100% Production Traffic;
  else (no)
    :Rollback Canary Deployment;
    stop
  endif
else (no)
  :Notify Author in Slack;
  stop
endif
stop
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("state", "State", DiagramKind.State, """
@startuml
title Payment Transaction State Machine

[*] --> Initiated : createPayment()
Initiated --> Authorized : 3DS verified
Initiated --> Failed : validation error

Authorized --> Captured : capture()
Authorized --> Voided : cancelBeforeCapture()

Captured --> Settled : clearingBatchComplete
Captured --> Refunded : fullRefund()

Settled --> Refunded : chargebackOrRefund()
Failed --> [*]
Voided --> [*]
Refunded --> [*]
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("usecase", "Use Case", DiagramKind.UseCase, """
@startuml
title Checkout Platform Use Cases
left to right direction

actor "Customer" as Customer
actor "Operations Admin" as Admin
actor "Payment Gateway" as PSP

rectangle "Checkout Platform" {
  usecase "Browse Catalog" as UC1
  usecase "Place Order" as UC2
  usecase "Verify Identity (3DS)" as UC3
  usecase "Apply Promo Code" as UC4
  usecase "Issue Refund" as UC5
}

Customer --> UC1
Customer --> UC2
UC2 .> UC3 : <<include>>
UC4 .> UC2 : <<extend>>
UC3 --> PSP
Admin --> UC5
UC5 --> PSP
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("deployment", "Deployment", DiagramKind.Deployment, """
@startuml
title Production Cloud Deployment

node "Cloudflare Edge" as Edge {
  artifact "TLS + WAF" as WAF
}

cloud "AWS VPC" {
  node "Kubernetes Cluster" as K8s {
    artifact "api-gateway:v2.4" as APIGW
    artifact "billing-worker:v1.9" as Worker
  }
  database "Primary RDS" as RDS
  storage "S3 Audit Bucket" as S3
}

WAF --> APIGW : mTLS
APIGW --> Worker : gRPC
APIGW --> RDS : Read / Write
Worker --> RDS : Transactions
Worker --> S3 : Daily Exports
@enduml
""", isBuiltIn: true),

        new DiagramTemplate("mindmap", "MindMap", DiagramKind.Mindmap, """
@startmindmap
* System Architecture Review
** Reliability
*** Idempotency Keys
*** Circuit Breakers
*** Graceful Degradation
** Data & Storage
*** Read Replicas
*** Partitioning Strategy
*** Backup & Point-in-Time Recovery
** Observability
*** Structured Logs
*** Distributed Tracing
*** SLO / Error Budget Alerts
** Security
*** Mutual TLS
*** Least-Privilege IAM
*** Secret Rotation
@endmindmap
""", isBuiltIn: true),

        new DiagramTemplate("wbs", "WBS", DiagramKind.Wbs, """
@startwbs
* Platform Launch
** Architecture & Contracts
*** API OpenAPI Specs
*** Kafka Event Schemas
*** ER Data Modeling
** Core Implementation
*** Auth & Sessions
*** Order Orchestrator
*** Ledger Settlement
** Verification & Rollout
*** Load & Chaos Testing
*** Canary Dashboards
@endwbs
""", isBuiltIn: true),

        new DiagramTemplate("bpmn-process", "BPMN Process", DiagramKind.Bpmn, """
<?xml version="1.0" encoding="UTF-8"?>
<bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                  xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                  xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                  xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                  xmlns:di="http://www.omg.org/spec/DD/20100524/DI"
                  id="Definitions_OrderApproval"
                  targetNamespace="http://bpmn.io/schema/bpmn">
  <bpmn:process id="Process_OrderApproval" name="Order Approval" isExecutable="false">
    <bpmn:startEvent id="StartEvent_1" name="Order Received">
      <bpmn:outgoing>Flow_1</bpmn:outgoing>
    </bpmn:startEvent>
    <bpmn:userTask id="Activity_ReviewOrder" name="Review Order">
      <bpmn:incoming>Flow_1</bpmn:incoming>
      <bpmn:outgoing>Flow_2</bpmn:outgoing>
    </bpmn:userTask>
    <bpmn:exclusiveGateway id="Gateway_Approved" name="Approved?">
      <bpmn:incoming>Flow_2</bpmn:incoming>
      <bpmn:outgoing>Flow_Yes</bpmn:outgoing>
      <bpmn:outgoing>Flow_No</bpmn:outgoing>
    </bpmn:exclusiveGateway>
    <bpmn:serviceTask id="Activity_FulfillOrder" name="Fulfill Order">
      <bpmn:incoming>Flow_Yes</bpmn:incoming>
      <bpmn:outgoing>Flow_3</bpmn:outgoing>
    </bpmn:serviceTask>
    <bpmn:sendTask id="Activity_NotifyRejection" name="Notify Rejection">
      <bpmn:incoming>Flow_No</bpmn:incoming>
      <bpmn:outgoing>Flow_4</bpmn:outgoing>
    </bpmn:sendTask>
    <bpmn:endEvent id="Event_Completed" name="Order Completed">
      <bpmn:incoming>Flow_3</bpmn:incoming>
    </bpmn:endEvent>
    <bpmn:endEvent id="Event_Rejected" name="Order Rejected">
      <bpmn:incoming>Flow_4</bpmn:incoming>
    </bpmn:endEvent>
    <bpmn:sequenceFlow id="Flow_1" sourceRef="StartEvent_1" targetRef="Activity_ReviewOrder" />
    <bpmn:sequenceFlow id="Flow_2" sourceRef="Activity_ReviewOrder" targetRef="Gateway_Approved" />
    <bpmn:sequenceFlow id="Flow_Yes" name="Yes" sourceRef="Gateway_Approved" targetRef="Activity_FulfillOrder" />
    <bpmn:sequenceFlow id="Flow_No" name="No" sourceRef="Gateway_Approved" targetRef="Activity_NotifyRejection" />
    <bpmn:sequenceFlow id="Flow_3" sourceRef="Activity_FulfillOrder" targetRef="Event_Completed" />
    <bpmn:sequenceFlow id="Flow_4" sourceRef="Activity_NotifyRejection" targetRef="Event_Rejected" />
  </bpmn:process>
  <bpmndi:BPMNDiagram id="BPMNDiagram_1">
    <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="Process_OrderApproval">
      <bpmndi:BPMNShape id="Shape_StartEvent_1" bpmnElement="StartEvent_1">
        <dc:Bounds x="160" y="162" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="139" y="205" width="78" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_ReviewOrder" bpmnElement="Activity_ReviewOrder">
        <dc:Bounds x="250" y="140" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Gateway_Approved" bpmnElement="Gateway_Approved" isMarkerVisible="true">
        <dc:Bounds x="405" y="155" width="50" height="50" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="403" y="125" width="54" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_FulfillOrder" bpmnElement="Activity_FulfillOrder">
        <dc:Bounds x="515" y="140" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_NotifyRejection" bpmnElement="Activity_NotifyRejection">
        <dc:Bounds x="515" y="260" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Event_Completed" bpmnElement="Event_Completed">
        <dc:Bounds x="672" y="162" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="648" y="205" width="84" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Event_Rejected" bpmnElement="Event_Rejected">
        <dc:Bounds x="672" y="282" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="652" y="325" width="76" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNEdge id="Edge_Flow_1" bpmnElement="Flow_1">
        <di:waypoint x="196" y="180" />
        <di:waypoint x="250" y="180" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_2" bpmnElement="Flow_2">
        <di:waypoint x="350" y="180" />
        <di:waypoint x="405" y="180" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_Yes" bpmnElement="Flow_Yes">
        <di:waypoint x="455" y="180" />
        <di:waypoint x="515" y="180" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="476" y="162" width="18" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_No" bpmnElement="Flow_No">
        <di:waypoint x="430" y="205" />
        <di:waypoint x="430" y="300" />
        <di:waypoint x="515" y="300" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="438" y="250" width="15" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_3" bpmnElement="Flow_3">
        <di:waypoint x="615" y="180" />
        <di:waypoint x="672" y="180" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_4" bpmnElement="Flow_4">
        <di:waypoint x="615" y="300" />
        <di:waypoint x="672" y="300" />
      </bpmndi:BPMNEdge>
    </bpmndi:BPMNPlane>
  </bpmndi:BPMNDiagram>
</bpmn:definitions>
""", isBuiltIn: true),

        new DiagramTemplate("bpmn-collaboration", "BPMN Collaboration", DiagramKind.Bpmn, """
<?xml version="1.0" encoding="UTF-8"?>
<bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                  xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL"
                  xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI"
                  xmlns:dc="http://www.omg.org/spec/DD/20100524/DC"
                  xmlns:di="http://www.omg.org/spec/DD/20100524/DI"
                  id="Definitions_Collaboration"
                  targetNamespace="http://bpmn.io/schema/bpmn">
  <bpmn:collaboration id="Collaboration_1">
    <bpmn:participant id="Participant_Customer" name="Customer" processRef="Process_Customer" />
    <bpmn:participant id="Participant_Support" name="Support Service" processRef="Process_Support" />
    <bpmn:messageFlow id="MessageFlow_Request" name="Ticket" sourceRef="Task_SubmitTicket" targetRef="StartEvent_TicketReceived" />
    <bpmn:messageFlow id="MessageFlow_Reply" name="Resolution" sourceRef="Task_SendResolution" targetRef="Event_ResolutionReceived" />
  </bpmn:collaboration>
  <bpmn:process id="Process_Customer" isExecutable="false">
    <bpmn:startEvent id="StartEvent_NeedHelp" name="Issue Found">
      <bpmn:outgoing>Flow_C1</bpmn:outgoing>
    </bpmn:startEvent>
    <bpmn:sendTask id="Task_SubmitTicket" name="Submit Ticket">
      <bpmn:incoming>Flow_C1</bpmn:incoming>
      <bpmn:outgoing>Flow_C2</bpmn:outgoing>
    </bpmn:sendTask>
    <bpmn:intermediateCatchEvent id="Event_ResolutionReceived" name="Resolution Received">
      <bpmn:incoming>Flow_C2</bpmn:incoming>
      <bpmn:outgoing>Flow_C3</bpmn:outgoing>
      <bpmn:messageEventDefinition id="MessageEventDef_Reply" />
    </bpmn:intermediateCatchEvent>
    <bpmn:endEvent id="EndEvent_Closed" name="Closed">
      <bpmn:incoming>Flow_C3</bpmn:incoming>
    </bpmn:endEvent>
    <bpmn:sequenceFlow id="Flow_C1" sourceRef="StartEvent_NeedHelp" targetRef="Task_SubmitTicket" />
    <bpmn:sequenceFlow id="Flow_C2" sourceRef="Task_SubmitTicket" targetRef="Event_ResolutionReceived" />
    <bpmn:sequenceFlow id="Flow_C3" sourceRef="Event_ResolutionReceived" targetRef="EndEvent_Closed" />
  </bpmn:process>
  <bpmn:process id="Process_Support" isExecutable="false">
    <bpmn:startEvent id="StartEvent_TicketReceived" name="Ticket Received">
      <bpmn:outgoing>Flow_S1</bpmn:outgoing>
      <bpmn:messageEventDefinition id="MessageEventDef_Req" />
    </bpmn:startEvent>
    <bpmn:userTask id="Task_Investigate" name="Investigate Issue">
      <bpmn:incoming>Flow_S1</bpmn:incoming>
      <bpmn:outgoing>Flow_S2</bpmn:outgoing>
    </bpmn:userTask>
    <bpmn:sendTask id="Task_SendResolution" name="Send Resolution">
      <bpmn:incoming>Flow_S2</bpmn:incoming>
      <bpmn:outgoing>Flow_S3</bpmn:outgoing>
    </bpmn:sendTask>
    <bpmn:endEvent id="EndEvent_Resolved" name="Done">
      <bpmn:incoming>Flow_S3</bpmn:incoming>
    </bpmn:endEvent>
    <bpmn:sequenceFlow id="Flow_S1" sourceRef="StartEvent_TicketReceived" targetRef="Task_Investigate" />
    <bpmn:sequenceFlow id="Flow_S2" sourceRef="Task_Investigate" targetRef="Task_SendResolution" />
    <bpmn:sequenceFlow id="Flow_S3" sourceRef="Task_SendResolution" targetRef="EndEvent_Resolved" />
  </bpmn:process>
  <bpmndi:BPMNDiagram id="BPMNDiagram_Collab">
    <bpmndi:BPMNPlane id="BPMNPlane_Collab" bpmnElement="Collaboration_1">
      <bpmndi:BPMNShape id="Shape_Participant_Customer" bpmnElement="Participant_Customer" isHorizontal="true">
        <dc:Bounds x="120" y="80" width="600" height="160" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_StartEvent_NeedHelp" bpmnElement="StartEvent_NeedHelp">
        <dc:Bounds x="182" y="142" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="170" y="185" width="61" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Task_SubmitTicket" bpmnElement="Task_SubmitTicket">
        <dc:Bounds x="270" y="120" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Event_ResolutionReceived" bpmnElement="Event_ResolutionReceived">
        <dc:Bounds x="522" y="142" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="514" y="105" width="52" height="27" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_EndEvent_Closed" bpmnElement="EndEvent_Closed">
        <dc:Bounds x="622" y="142" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="623" y="185" width="35" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNEdge id="Edge_Flow_C1" bpmnElement="Flow_C1">
        <di:waypoint x="218" y="160" />
        <di:waypoint x="270" y="160" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_C2" bpmnElement="Flow_C2">
        <di:waypoint x="370" y="160" />
        <di:waypoint x="522" y="160" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_C3" bpmnElement="Flow_C3">
        <di:waypoint x="558" y="160" />
        <di:waypoint x="622" y="160" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNShape id="Shape_Participant_Support" bpmnElement="Participant_Support" isHorizontal="true">
        <dc:Bounds x="120" y="290" width="600" height="160" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_StartEvent_TicketReceived" bpmnElement="StartEvent_TicketReceived">
        <dc:Bounds x="302" y="352" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="281" y="395" width="78" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Task_Investigate" bpmnElement="Task_Investigate">
        <dc:Bounds x="380" y="330" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_Task_SendResolution" bpmnElement="Task_SendResolution">
        <dc:Bounds x="510" y="330" width="100" height="80" />
      </bpmndi:BPMNShape>
      <bpmndi:BPMNShape id="Shape_EndEvent_Resolved" bpmnElement="EndEvent_Resolved">
        <dc:Bounds x="652" y="352" width="36" height="36" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="657" y="395" width="27" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNShape>
      <bpmndi:BPMNEdge id="Edge_Flow_S1" bpmnElement="Flow_S1">
        <di:waypoint x="338" y="370" />
        <di:waypoint x="380" y="370" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_S2" bpmnElement="Flow_S2">
        <di:waypoint x="480" y="370" />
        <di:waypoint x="510" y="370" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_Flow_S3" bpmnElement="Flow_S3">
        <di:waypoint x="610" y="370" />
        <di:waypoint x="652" y="370" />
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_MessageFlow_Request" bpmnElement="MessageFlow_Request">
        <di:waypoint x="320" y="200" />
        <di:waypoint x="320" y="352" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="325" y="263" width="30" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNEdge>
      <bpmndi:BPMNEdge id="Edge_MessageFlow_Reply" bpmnElement="MessageFlow_Reply">
        <di:waypoint x="540" y="330" />
        <di:waypoint x="540" y="178" />
        <bpmndi:BPMNLabel>
          <dc:Bounds x="546" y="254" width="52" height="14" />
        </bpmndi:BPMNLabel>
      </bpmndi:BPMNEdge>
    </bpmndi:BPMNPlane>
  </bpmndi:BPMNDiagram>
</bpmn:definitions>
""", isBuiltIn: true),

        new DiagramTemplate("markdown-doc", "Markdown Document", DiagramKind.Markdown, """
# Architecture Decision Record

## Context

Describe the background, constraints, and forces driving this change.

## Decision

- Primary approach and key trade-offs
- Open follow-up items

| Component | Owner | Status |
| --- | --- | --- |
| API Gateway | Platform | Proposed |
| Worker | Core | Ready |

```plantuml
@startuml
Client -> Gateway : HTTPS Request
Gateway -> Worker : Enqueue Job
@enduml
```
""", isBuiltIn: true),

        new DiagramTemplate("whiteboard-blank", "Whiteboard Canvas", DiagramKind.Whiteboard, WhiteboardSupport.BlankWhiteboardXml, isBuiltIn: true),

        new DiagramTemplate("mermaid-flowchart", "Mermaid Flowchart", DiagramKind.Mermaid, MermaidSupport.BlankFlowchart, isBuiltIn: true),
        new DiagramTemplate("mermaid-sequence", "Mermaid Sequence", DiagramKind.Mermaid, MermaidSupport.SequenceTemplate, isBuiltIn: true),
        new DiagramTemplate("mermaid-state", "Mermaid State Diagram", DiagramKind.Mermaid, MermaidSupport.StateTemplate, isBuiltIn: true),
        new DiagramTemplate("mermaid-er", "Mermaid ER Diagram", DiagramKind.Mermaid, MermaidSupport.ErTemplate, isBuiltIn: true),

        new DiagramTemplate("whiteboard-architecture", "System Architecture Whiteboard", DiagramKind.Whiteboard, WhiteboardSupport.StarterArchitectureXml, isBuiltIn: true),
        new DiagramTemplate("sql-ddl-ecommerce", "SQL DDL Schema", DiagramKind.SqlDdl, SqlDdlSupport.StarterEcommerceSqlDdl, isBuiltIn: true),
        new DiagramTemplate("dbml-schema", "DBML Schema", DiagramKind.Dbml, SqlDdlSupport.StarterEcommerceDbml, isBuiltIn: true),
        new DiagramTemplate("json-sample", "JSON Document", DiagramKind.JsonData, JsonDataSupport.StarterJson, isBuiltIn: true),
        new DiagramTemplate("http-requests", "HTTP Requests (.http)", DiagramKind.HttpRequest, JsonDataSupport.StarterHttpRequests, isBuiltIn: true)
    ];

    public List<DiagramTemplate> LoadTemplates()
    {
        var catalog = ReadCatalog();
        var result = new List<DiagramTemplate>(FactoryBuiltIns.Count + catalog.CustomTemplates.Count);
        foreach (var factory in FactoryBuiltIns)
        {
            if (catalog.BuiltInOverrides.TryGetValue(factory.Id, out var ov))
            {
                result.Add(new DiagramTemplate(factory.Id, ov.Name, ov.Kind, ov.Code, isBuiltIn: true));
            }
            else
            {
                result.Add(new DiagramTemplate(factory.Id, factory.Name, factory.Kind, factory.Code, isBuiltIn: true));
            }
        }
        foreach (var custom in catalog.CustomTemplates)
        {
            result.Add(new DiagramTemplate(custom.Id, custom.Name, custom.Kind, custom.Code, isBuiltIn: false));
        }
        return result;
    }

    public bool IsBuiltInCustomized(string id) =>
        ReadCatalog().BuiltInOverrides.ContainsKey(id);

    public DiagramTemplate? FactoryTemplateForId(string id) =>
        FactoryBuiltIns.FirstOrDefault(t => t.Id == id);

    public void SaveTemplate(DiagramTemplate template)
    {
        var catalog = ReadCatalog();
        var cleanedName = (template.Name ?? string.Empty).Trim();
        var finalName = cleanedName.Length == 0 ? template.Kind.DisplayName() : cleanedName;

        if (template.IsBuiltIn && FactoryTemplateForId(template.Id) is { } factory)
        {
            if (finalName == factory.Name && template.Kind == factory.Kind && template.Code == factory.Code)
            {
                catalog.BuiltInOverrides.Remove(factory.Id);
            }
            else
            {
                catalog.BuiltInOverrides[factory.Id] = new BuiltInOverride
                {
                    Name = finalName,
                    Kind = template.Kind,
                    Code = template.Code
                };
            }
        }
        else
        {
            var stored = new DiagramTemplate(template.Id, finalName, template.Kind, template.Code, isBuiltIn: false);
            int idx = catalog.CustomTemplates.FindIndex(t => t.Id == stored.Id);
            if (idx >= 0) catalog.CustomTemplates[idx] = stored;
            else catalog.CustomTemplates.Add(stored);
        }

        WriteCatalog(catalog);
    }

    public DiagramTemplate CreateCustomTemplate(string name, DiagramKind kind, string code)
    {
        var catalog = ReadCatalog();
        var trimmed = (name ?? string.Empty).Trim();
        var resolvedName = trimmed.Length == 0 ? "Untitled Template" : trimmed;
        var tpl = new DiagramTemplate($"custom-{Guid.NewGuid()}", resolvedName, kind, code, isBuiltIn: false);
        catalog.CustomTemplates.Add(tpl);
        WriteCatalog(catalog);
        return tpl;
    }

    public DiagramTemplate? ResetBuiltInTemplate(string id)
    {
        var catalog = ReadCatalog();
        catalog.BuiltInOverrides.Remove(id);
        WriteCatalog(catalog);
        return FactoryTemplateForId(id);
    }

    public void DeleteCustomTemplate(string id)
    {
        var catalog = ReadCatalog();
        catalog.CustomTemplates.RemoveAll(t => t.Id == id);
        WriteCatalog(catalog);
    }

    private PersistedCatalog ReadCatalog()
    {
        try
        {
            if (!File.Exists(StoragePath)) return new PersistedCatalog();
            var json = File.ReadAllText(StoragePath);
            return JsonSerializer.Deserialize<PersistedCatalog>(json, JsonOptions) ?? new PersistedCatalog();
        }
        catch
        {
            return new PersistedCatalog();
        }
    }

    private void WriteCatalog(PersistedCatalog catalog)
    {
        try
        {
            var dir = Path.GetDirectoryName(StoragePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(catalog, JsonOptions);
            File.WriteAllText(StoragePath, json);
        }
        catch
        {
            // Ignore IO errors on persistence
        }
    }
}
