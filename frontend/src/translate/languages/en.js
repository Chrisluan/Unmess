const messages = {
  en: {
    translations: {
      signup: {
        title: "Sign up",
        toasts: {
          success: "User created successfully! Please login!",
          fail: "Error creating user. Check the reported data.",
        },
        form: {
          name: "Name",
          email: "Email",
          password: "Password",
        },
        buttons: {
          submit: "Register",
          login: "Already have an account? Log in!",
        },
      },
      login: {
        title: "Login",
        form: {
          email: "Email",
          password: "Password",
        },
        buttons: {
          submit: "Enter",
          register: "Don't have an account? Register!",
        },
      },
      auth: {
        toasts: {
          success: "Login successfully!",
        },
      },
      dashboard: {
        period: {
          today: "Today",
          week: "7 days",
          month: "Month",
          all: "All",
          custom: "Range",
          from: "From",
          to: "To",
          apply: "Apply",
        },
        charts: {
          perDay: {
            title: "Chats today: ",
          },
        },
        messages: {
          inAttendance: {
            title: "In Service"
          },
          waiting: {
            title: "Waiting"
          },
          closed: {
            title: "Closed"
          }
        },
        metrics: {
          avgFirstResponse: "Avg. first response time",
          avgResolution: "Avg. resolution time",
          resolutionRate: "Resolution rate",
          stalePending: "Waiting over 30min",
          newContacts: "New contacts",
          byHour: "Volume by hour of day",
          byDay: "Volume by day",
          byConnection: "Chats by connection",
          avgHandling: "Avg. handling time",
          totalPeriod: "Total in period",
          closed: "Closed",
          byAgent: "Performance by agent",
          byQueue: "Chats by queue",
          byClosingStatus: "Closing reasons",
          noData: "No closed chats with a defined status yet.",
          table: {
            agent: "Agent",
            total: "Total",
            avgFirstResponse: "First response",
            avgHandling: "Handling",
          },
        }
      },
      connections: {
        title: "Connections",
        toasts: {
          deleted: "WhatsApp connection deleted sucessfully!",
        },
        confirmationModal: {
          deleteTitle: "Delete",
          deleteMessage: "Are you sure? It cannot be reverted.",
          disconnectTitle: "Disconnect",
          disconnectMessage: "Are you sure? You'll need to read QR Code again.",
        },
        buttons: {
          add: "Add WhatsApp",
          disconnect: "Disconnect",
          tryAgain: "Try Again",
          qrcode: "QR CODE",
          newQr: "New QR CODE",
          connecting: "Connectiing",
        },
        toolTips: {
          disconnected: {
            title: "Failed to start WhatsApp session",
            content:
              "Make sure your cell phone is connected to the internet and try again, or request a new QR Code",
          },
          qrcode: {
            title: "Waiting for QR Code read",
            content:
              "Click on 'QR CODE' button and read the QR Code with your cell phone to start session",
          },
          connected: {
            title: "Connection established",
          },
          timeout: {
            title: "Connection with cell phone has been lost",
            content:
              "Make sure your cell phone is connected to the internet and WhatsApp is open, or click on 'Disconnect' button to get a new QRcode",
          },
          duplicated: {
            title: "This number is already used by another connection",
            content:
              "The QR Code was scanned with a phone that is already linked to another connection. Two connections on the same number duplicate every ticket. Scan the new QR Code with the correct phone.",
          },
        },
        table: {
          name: "Name",
          number: "Number",
          status: "Status",
          lastUpdate: "Last Update",
          default: "Default",
          actions: "Actions",
          session: "Session",
        },
      },
      whatsappModal: {
        title: {
          add: "Add WhatsApp",
          edit: "Edit WhatsApp",
        },
        form: {
          farewellMessage: "Farewell message",
          name: "Name",
          default: "Default",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "WhatsApp saved successfully.",
      },
      qrCode: {
        message: "Read QrCode to start the session",
      },
      contacts: {
        title: "Contacts",
        toasts: {
          deleted: "Contact deleted sucessfully!",
        },
        searchPlaceholder: "Search ...",
        known: {
          badge: "Known",
          set: "Mark as a known person (kept out of Opportunities)",
          unset: "Stop treating as a known person",
          toastSet: "Contact marked as known. Their chats go to the Known tab.",
          toastUnset: "Contact unmarked. Their chats go back to Opportunities.",
        },
        confirmationModal: {
          deleteTitle: "Delete",
          importTitlte: "Import contacts",
          deleteMessage:
            "Are you sure you want to delete this contact? All related chats will be lost.",
          importMessage: "Do you want to import all contacts from the phone?",
        },
        buttons: {
          import: "Import Contacts",
          add: "Add Contact",
        },
        table: {
          name: "Name",
          whatsapp: "WhatsApp",
          email: "Email",
          actions: "Actions",
        },
      },
      contactModal: {
        title: {
          add: "Add contact",
          edit: "Edit contact",
        },
        form: {
          mainInfo: "Contact details",
          extraInfo: "Additional information",
          name: "Name",
          number: "Whatsapp number",
          email: "Email",
          extraName: "Field name",
          extraValue: "Value",
        },
        buttons: {
          addExtraInfo: "Add information",
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "Contact saved successfully.",
      },
      customers: {
        title: "Customers",
        toasts: {
          deleted: "Customer deleted successfully!",
        },
        searchPlaceholder: "Search by name, document or phone...",
        confirmationModal: {
          deleteTitle: "Delete customer",
          deleteMessage: "Are you sure you want to delete this customer?",
        },
        buttons: {
          add: "Add Customer",
        },
        table: {
          name: "Name",
          document: "Document",
          phone: "Phone",
          segment: "Segment",
          status: "Status",
          actions: "Actions",
        },
        status: {
          lead: "Lead",
          active: "Active",
          inactive: "Inactive",
        },
      },
      crm: {
        title: "CRM",
        searchPlaceholder: "Search by deal or customer...",
        emptyBoards: "No boards in your access. Ask whoever administers the system to add you to the boards you work on.",
        emptyStages: "No columns configured on this board.",
        emptyStage: "No deals in this column",
        filters: {
          responsible: "Owner",
          all: "All",
          status: "Lost",
          onlyOpen: "Hidden",
          withClosed: "Visible",
        },
        buttons: {
          addDeal: "New Deal",
          boards: "Boards",
          stages: "Columns",
          cancel: "Cancel",
          save: "Save",
          create: "Create",
          add: "Add",
          close: "Close",
          edit: "Edit",
          delete: "Delete",
        },
        summary: {
          pipeline: "In pipeline",
          inProgress: "Sales in progress",
          billed: "Billed",
          conversion: "Conversion",
          deals: "{{count}} deal(s)",
          lost: "{{count}} lost",
        },
        status: {
          open: "Open",
          moved: "Advanced",
          won: "Billed",
          lost: "Lost",
        },
        stageType: {
          open: "Work",
          lost: "Loss",
        },
        toasts: {
          dealCreated: "Deal created successfully!",
          dealUpdated: "Deal updated successfully!",
          dealDeleted: "Deal deleted successfully!",
          activityDeleted: "Entry deleted successfully!",
          stageCreated: "Column created successfully!",
          stageDeleted: "Column deleted successfully!",
          boardCreated: "Board created successfully!",
          boardDeleted: "Board deleted successfully!",
          advanced: "Card completed — moved to {{board}}",
          billed: "Sale billed!",
        },
        dealModal: {
          title: {
            add: "New deal",
            edit: "Edit deal",
          },
          form: {
            title: "Deal title",
            customer: "Customer",
            value: "Value",
            expectedCloseAt: "Expected close date",
            stage: "Stage",
            responsible: "Owner",
            noResponsible: "No owner",
            notes: "Notes",
          },
          validation: {
            titleRequired: "Title is required",
            titleShort: "Title too short",
            titleLong: "Title too long",
            valueNegative: "Value cannot be negative",
            valueInvalid: "Enter a numeric value",
          },
        },
        details: {
          tickets: "Linked chats",
          timeline: "History",
          notePlaceholder: "Write a note...",
          taskPlaceholder: "Describe the task...",
          asTask: "As task",
          emptyTimeline: "No entries yet.",
        },
        activity: {
          dueAt: "due",
          created: "Deal created in {{body}}",
          stage_change: "Moved: {{body}}",
          board_out: "Completed the board: {{body}}",
          board_in: "Received from previous board: {{body}}",
        },
        lostModal: {
          title: "Mark as lost",
          message: 'Why was "{{title}}" lost? The reason is optional.',
          reason: "Lost reason",
          confirm: "Mark as lost",
        },
        confirmationModal: {
          deleteTitle: "Delete deal",
          deleteMessage:
            "Are you sure you want to delete this deal? Its history will be deleted too.",
        },
        stagesModal: {
          title: "Board columns",
          help: "The Entry column is where a card arriving from another board lands (one per board). Exit columns complete the board and send the card onward — there can be several, each with its own destination. With no destination set, the card follows the board order.",
          initial: "Entry",
          initialHelp: "Where a card arriving from another board lands",
          final: "Exit",
          finalHelp: "Completes the board and sends the card to its destination",
          sendTo: "Send to:",
          targetBoard: "Board",
          targetStage: "Column",
          nextInLine: "Next in order",
          entryColumn: "Entry column",
          newStage: "New column name",
          moveUp: "Move left",
          moveDown: "Move right",
          deleteTitle: "Delete column",
          deleteMessage:
            "Are you sure you want to delete this column? It must be empty.",
        },
        boardsModal: {
          title: "Workflow boards",
          help: "The order defines the card path: an exit column with no destination of its own sends to the next board on this list. The last board is the one that bills the sale.",
          newBoard: "New board name",
          columns: "{{count}} column(s)",
          moveUp: "Move up",
          moveDown: "Move down",
          lastBoardNote: 'Completing "{{board}}" closes the sale as billed.',
          deleteTitle: "Delete board",
          deleteMessage:
            "Are you sure you want to delete this board? It must have no active deals.",
        },
      },
      customerModal: {
        title: {
          add: "Add customer",
          edit: "Edit customer",
        },
        form: {
          mainInfo: "Main details",
          addressInfo: "Address",
          crmInfo: "Business information",
          personType: "Person type",
          personTypePF: "Individual",
          personTypePJ: "Company",
          name: "Legal name",
          tradeName: "Trade name",
          document: "Document (CPF/CNPJ)",
          stateRegistration: "State registration",
          email: "Email",
          phone: "Phone",
          whatsapp: "WhatsApp",
          zipCode: "Zip code",
          zipCodeHelper: "Fills the address automatically",
          street: "Street",
          addressNumber: "Number",
          complement: "Complement",
          neighborhood: "Neighborhood",
          city: "City",
          state: "State",
          segment: "Business segment",
          origin: "Origin",
          status: "Status",
          notes: "Notes",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "Customer saved successfully.",
      },
      quickAnswersModal: {
        title: {
          add: "Add Quick Reply",
          edit: "Edit Quick Answer",
        },
        form: {
          shortcut: "Shortcut",
          message: "Quick Reply",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "Quick Reply saved successfully.",
      },
      queueModal: {
        title: {
          add: "Add queue",
          edit: "Edit queue",
        },
        form: {
          name: "Name",
          color: "Color",
          greetingMessage: "Greeting Message",
          isDefault: "Default queue",
          isDefaultHelp: "Conversations without a queue automatically fall into this one. Only one default queue is allowed at a time.",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
      },
      userModal: {
        title: {
          add: "Add user",
          edit: "Edit user",
        },
        form: {
          name: "Name",
          email: "Email",
          password: "Password",
          profile: "Profile",
          whatsapp: "Default Connection",
          maxSimultaneousTickets: "Simultaneous chat limit",
          maxSimultaneousTicketsHelper:
            "0 = unlimited. Used by automatic chat distribution.",
        },
        profiles: {
          vendedor: "Salesperson",
          producao: "Production",
          instalacao: "Installation",
          financeiro: "Finance",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "User saved successfully.",
      },
      chat: {
        noTicketMessage: "Select a chat to start chatting.",
      },
      ticketsManager: {
        buttons: {
          newTicket: "New",
          filters: "Filters",
          clearFilters: "Clear filters",
        },
      },
      ticketsQueueSelect: {
        placeholder: "Queues",
      },
      ticketsWhatsappSelect: {
        placeholder: "Connections",
        allConnections: "All numbers",
        multiple: "{{count}} numbers",
        tooltip: "Filter chats by WhatsApp number",
        disconnected: "Disconnected",
      },
      tickets: {
        toasts: {
          deleted: "The chat you were on has been deleted.",
        },
        notification: {
          message: "Message from",
        },
        tabs: {
          open: { title: "Inbox" },
          closed: { title: "Resolved" },
          groups: { title: "Groups" },
          search: { title: "Search" },
        },
        search: {
          placeholder: "Search by name, message or protocol",
        },
        buttons: {
          showAll: "All",
        },
      },
      transferTicketModal: {
        title: "Transfer Chat",
        fieldLabel: "Type to search for users",
        fieldQueueLabel: "Transfer to queue",
        fieldConnectionLabel: "Transfer to connection",
        fieldQueuePlaceholder: "Please select a queue",
        fieldConnectionPlaceholder: "Please select a connection",
        noOptions: "No user found with this name",
        removeQueueHelp: "If you remove the queue and none is left, the ticket automatically falls into the default queue.",
        buttons: {
          ok: "Transfer",
          cancel: "Cancel",
          removeUser: "Remove agent",
          removeQueue: "Remove queue",
        },
      },
      ticketsList: {
        lastMessageFromMe: "The last message was ours",
        pendingHeader: "Queue",
        assignedHeader: "Working on",
        myTicketsHeader: "Mine",
        attendingHeader: "Attending",
        waitingHeader: "Opportunities",
        knownHeader: "Known",
        noTicketsTitle: "Nothing here!",
        noTicketsMessage: "No chats found with this status or search term.",
        connectionTitle: "Connection that is currently being used.",
        waitingFor: "How long the customer has been waiting",
        protocol: "Chat protocol",
        unread: "{{count}} new unread message(s)",
        pendingBar: {
          readOnly: "You are only viewing. Accept the ticket to reply.",
          accept: "Accept ticket",
        },
        buttons: {
          accept: "Accept",
        },
      },
      ticketsTagSelect: {
        all: "Tags",
        multiple: "{{count}} tags",
        tooltip: "Filter chats by tag",
      },
      ticketsUserSelect: {
        all: "Agents",
        multiple: "{{count}} agents",
        tooltip: "Filter chats by assigned agent",
      },
      ticketTags: {
        placeholder: "Add tag...",
      },
      tags: {
        description:
          "Tags help classify and filter conversations in the attendance panel.",
        saved: "Tag saved successfully.",
        deleted: "Tag deleted successfully.",
        confirmDelete: "Delete tag",
        confirmDeleteMessage:
          "The tag will be removed from every conversation it is applied to.",
        empty: "No tags registered yet.",
        form: {
          name: "Tag name",
          color: "Color",
          add: "Add",
          save: "Save",
          cancel: "Cancel",
        },
        table: {
          tag: "Tag",
          actions: "Actions",
        },
      },
      ticketInfo: {
        protocolTooltip: "Chat protocol (click to copy)",
        protocolCopied: "Protocol copied.",
      },
      forwardMessageModal: {
        title: "Forward message",
        helper: "Pick the contact that will receive this message.",
        fieldLabel: "Type to search for a contact",
        noOptions: "No contact found",
        success: "Message forwarded.",
        buttons: { confirm: "Forward", cancel: "Cancel" },
      },
      closeTicketModal: {
        closingMessage: "Automatic message",
        sendClosingMessage: "Send this message to the customer",
        title: "Close chat",
        status: "Closing reason",
        none: "No reason",
        requiredHelper: "Select a closing reason to finish this chat.",
        optionalHelper: "You may record a closing reason. It is optional.",
        noStatuses:
          "No closing status registered. Configure it in Settings › Closing Statuses.",
        buttons: {
          confirm: "Close",
          cancel: "Cancel",
        },
      },
      newTicketModal: {
        title: "Create Chat",
        fieldLabel: "Type to search for a contact",
        add: "Add",
        connection: "Send from number",
        connectionHelper: "The contact will receive the message from this number.",
        noConnection: "No active connection. Connect a number in Settings › Connections.",
        buttons: {
          ok: "Save",
          cancel: "Cancel",
        },
      },
      mainDrawer: {
        sections: {
          favorites: "Favorites",
          operation: "Operations",
          commercial: "Sales",
          finance: "Finance",
          system: "System administration",
          platform: "Platform",
        },
        favorites: {
          add: "Pin to Favorites",
          remove: "Unpin from Favorites",
        },
        listItems: {
          dashboard: "Dashboard",
          connections: "Connections",
          tickets: "Chats",
          contacts: "Contacts",
          customers: "Customers",
          crm: "CRM",
          financePos: "Point of sale",
          financeMetrics: "Metrics",
          financeReceivables: "Receivables",
          financePayables: "Payables",
          financeCashflow: "Cash flow",
          financeSettings: "Finance settings",
          cadastros: "Records",
          queues: "Queues",
          superAdmin: "Company Management",
          companies: "Companies",
          users: "Users",
          roles: "Roles and access",
          settings: "Settings",
        },
        appBar: {
          user: {
            profile: "Profile",
            logout: "Logout",
          },
        },
      },
      notifications: {
        noTickets: "No notifications.",
      },
      queues: {
        title: "Queues",
        table: {
          name: "Name",
          color: "Color",
          greeting: "Greeting message",
          isDefault: "Default",
          actions: "Actions",
        },
        buttons: {
          add: "Add queue",
        },
        confirmationModal: {
          deleteTitle: "Delete",
          deleteMessage:
            "Are you sure? It cannot be reverted! Chats in this queue will still exist, but will not have any queues assigned.",
        },
      },
      companies: {
        title: "Companies",
        table: {
          name: "Name",
          document: "Document",
          email: "Email",
          plan: "Plan",
          status: "Status",
          actions: "Actions",
        },
        buttons: {
          add: "Add company",
        },
        status: {
          active: "Active",
          suspended: "Suspended",
          canceled: "Canceled",
        },
        confirmationModal: {
          deleteTitle: "Delete",
          deleteMessage:
            "Are you sure? It cannot be reverted! You can only delete companies with no users linked to them.",
        },
        toasts: {
          deleted: "Company deleted successfully!",
        },
      },
      companyModal: {
        title: {
          add: "Add Company",
          edit: "Edit Company",
        },
        form: {
          companyData: "Company Data",
          name: "Name",
          document: "Document",
          email: "Email",
          phone: "Phone",
          plan: "Plan",
          planBasic: "Basic",
          planPro: "Pro",
          planEnterprise: "Enterprise",
          status: "Status",
          statusActive: "Active",
          statusSuspended: "Suspended",
          statusCanceled: "Canceled",
          adminData: "Admin User",
          adminName: "Admin name",
          adminEmail: "Admin email",
          adminPassword: "Admin password",
        },
        buttons: {
          okAdd: "Add",
          okEdit: "Save",
          cancel: "Cancel",
        },
        success: "Company saved successfully!",
      },
      queueSelect: {
        inputLabel: "Queues",
      },
      quickAnswers: {
        title: "Quick Answers",
        table: {
          shortcut: "Shortcut",
          message: "Quick Reply",
          actions: "Actions",
        },
        buttons: {
          add: "Add Quick Reply",
        },
        toasts: {
          deleted: "Quick Reply deleted successfully.",
        },
        searchPlaceholder: "Search...",
        confirmationModal: {
          deleteTitle: "Are you sure you want to delete this Quick Reply: ",
          deleteMessage: "This action cannot be undone.",
        },
      },
      users: {
        title: "Users",
        actions: {
          edit: "Edit user",
          delete: "Delete user",
          access: "Set role and permissions",
        },
        noRole: "no role",
        hasExceptions: "+ exceptions",
        hasExceptionsHelp:
          "This person has permissions granted or blocked beyond their role.",
        table: {
          name: "Name",
          email: "Email",
          role: "Role",
          whatsapp: "Default Connection",
          status: "Status",
          online: "Online",
          offline: "Offline",
          maxSimultaneousTickets: "Limit",
          actions: "Actions",
        },
        buttons: {
          add: "Add user",
        },
        toasts: {
          deleted: "User deleted sucessfully.",
        },
        confirmationModal: {
          deleteTitle: "Delete",
          deleteMessage:
            "All user data will be lost. Users' open chats will be moved to queue.",
        },
      },
      cadastros: {
        title: "Records",
        description:
          "The lists your company keeps so the system can work: what it sells, what it answers on the spot, how it labels chats and how it closes them.",
        tabs: {
          products: "Products",
          quickAnswers: "Quick answers",
          tags: "Tags",
          autoMessages: "Automatic messages",
          ticketStatuses: "Closing statuses",
        },
      },
      tabbedPage: {
        readOnly:
          "You have read-only access to this screen. To change it, ask for edit permission.",
      },
      settings: {
        success: "Settings saved successfully.",
        title: "Settings",
        description:
          "How the system behaves, where it speaks from, when it is open and how it looks. Tags, automatic messages and closing statuses live under Records; users, roles and queues are next to it.",
        tabs: {
          general: "General",
          connections: "Connections",
          businessHours: "Business Hours",
          branding: "Branding",
        },
        general: {
          sections: {
            attendance: "Attendance rules",
            experience: "Agent experience",
          },
          autoAssignTickets: {
            label: "Automatic chat distribution",
            helper:
              "New chats are handed to the online agent in the queue with the fewest open conversations. Respects each agent's individual limit.",
          },
          requireClosingStatus: {
            label: "Require status on close",
            helper:
              "The agent must pick a closing reason before finishing the chat.",
          },
          allowAgentSeeAllTickets: {
            label: "Agents can see chats from other queues",
            helper:
              "When off, each agent only sees chats from the queues they belong to.",
          },
          autoCloseInactiveHours: {
            label: "Close idle chats after (hours)",
            helper: "0 disables auto-close. Checked every 5 minutes by the server.",
          },
          reopenTicketWindowHours: {
            label: "Reopen window (hours)",
            helper:
              "A new message within this period reopens the contact's last chat instead of creating another.",
          },
          signMessages: {
            label: "Sign messages with the agent's name",
            helper: "Sets the default for new agents. Each one can toggle it in the chat screen.",
          },
          notificationSound: {
            label: "Notification sound",
            helper: "Plays an audible alert when a message arrives in a chat that is not open.",
          },
        },
        buttons: {
          save: "Save",
        },
        settings: {
          userCreation: {
            name: "User creation",
            options: {
              enabled: "Enabled",
              disabled: "Disabled",
            },
          },
          apiToken: {
            name: "API Token",
            generate: "Generate new token",
            helper: "Use this token to authenticate external integrations with this company's messages API.",
          },
        },
        holidays: {
          title: "Holidays and exceptions",
          description:
            "On the dates below the company counts as closed, even if the weekday is marked as a business day.",
          saved: "Holiday added.",
          deleted: "Holiday removed.",
          confirmDelete: "Remove holiday",
          confirmDeleteMessage: "The date goes back to the normal business hours.",
          empty: "No holidays registered.",
          everyYear: "every year",
          form: {
            name: "Description",
            date: "Date",
            recurring: "Repeats every year",
            add: "Add",
          },
          table: { name: "Description", date: "Date", actions: "Actions" },
        },
        businessHours: {
          description: "Set the days and hours your company provides service. Outside this period, the automatic message configured in the 'Automatic Messages' tab can be sent to the customer.",
          table: {
            day: "Day",
            enabled: "Enabled",
            start: "Start",
            end: "End",
          },
          weekDays: {
            0: "Sunday",
            1: "Monday",
            2: "Tuesday",
            3: "Wednesday",
            4: "Thursday",
            5: "Friday",
            6: "Saturday",
          },
        },
        ticketStatuses: {
          buttons: {
            add: "Add status",
            cancel: "Cancel",
            okAdd: "Add",
            okEdit: "Save",
          },
          table: {
            name: "Name",
            type: "Type",
            default: "Default",
            actions: "Actions",
          },
          types: {
            pending: "Waiting",
            open: "In service",
            closed: "Closed",
          },
          yes: "Yes",
          no: "No",
          confirmationModal: {
            deleteTitle: "Delete",
            deleteMessage: "Are you sure? This action cannot be undone!",
          },
          toasts: {
            deleted: "Status deleted successfully!",
          },
          success: "Status saved successfully!",
          modal: {
            closingMessage: "Automatic closing message",
            closingMessageHelp: "Sent to the customer when closing with this reason, if the agent confirms. Supports {{name}}.",
            title: {
              add: "Add Status",
              edit: "Edit Status",
            },
            name: "Status name",
            color: "Color",
            type: "Linked to",
            isDefault: "Use as default for this type",
          },
        },
        branding: {
          title: "Company identity",
          description:
            "Name and logo shown in the sidebar and at the top of the system, for every agent.",
          nameLabel: "Company name",
          nameHelp: "Leave blank to use the system name (Unmess).",
          choose: "Choose logo",
          remove: "Remove logo",
          save: "Save",
          saved: "Branding updated!",
          fileHelp: "PNG, JPG, WEBP or SVG, up to 2 MB. Square works best.",
          invalidType: "Unsupported format. Use PNG, JPG, WEBP or SVG.",
          tooLarge: "Image too large. The limit is 2 MB.",
        },
        autoMessages: {
          outOfHours: {
            toggle: "Send automatic message outside business hours",
            description: "Automatically sent when the customer starts a conversation outside the configured business hours.",
            placeholder: "E.g.: Hi {{cliente.nome}}, we're currently outside business hours. We'll get back to you soon!",
          },
          transfer: {
            toggle: "Send automatic message when transferring a chat",
            description: "Automatically sent when a chat is transferred to another agent or queue.",
            placeholder: "E.g.: Hi {{cliente.nome}}, your chat was transferred to {{setor}} and will continue with {{atendente}}.",
          },
        },
      },
      audioPlayer: {
        play: "Play",
        pause: "Pause",
        speed: "Playback speed",
        position: "Audio position",
        download: "Download the audio",
      },
      messagesList: {
        openPdf: "Open the PDF",
        retry: "Try again",
        discard: "Discard",
        sendFailed: "Not delivered",
        quotedOtherTicket: "from another ticket",
        quotedOtherTicketTooltip:
          "This message belongs to another ticket with this contact. Click to open that conversation at the quoted message.",
        quotedGoTo: "Go to the quoted message",
        quotedNotLoaded: "Could not find the quoted message in this history.",
        ack: {
          sending: "Sending",
          sent: "Sent to WhatsApp",
          delivered: "Delivered to the contact",
          read: "Read",
          played: "Played",
          failed: "Sending failed",
        },
        internalNote: "Internal note",
        fromApp: "from phone",
        edited: "edited",
        fromAppTooltip:
          "Sent from the WhatsApp app on the phone, outside the system",
        searchPlaceholder: "Search in this conversation",
        searchResults: "{{count}} result(s)",
        header: {
          assignedTo: "Assigned to:",
          buttons: {
            return: "Return",
            resolve: "Resolve",
            reopen: "Reopen",
            accept: "Accept",
          },
        },
      },
      messagesInput: {
        captionPlaceholder: "Write a caption (optional)",
        filesSelected: "{{count}} files selected",
        tooltips: {
          emoji: "Emoji",
          stickers: "Stickers",
          attach: "Attach a file",
          send: "Send (Enter)",
          record: "Record audio",
          cancelAttach: "Discard the attachments",
          sendAttach: "Send the attachments",
          removeAttach: "Remove this attachment",
        },
        placeholderOpen: "Type a message or press ''/'' to use the registered quick responses",
        placeholderClosed: "Reopen or accept this chat to send a message.",
        signMessage: "Sign",
        internalNoteTooltip: "Internal note (team only)",
        placeholderInternalNote:
          "Internal note — will not be sent to the customer",
      },
      contactDrawer: {
        header: "Contact details",
        customer: {
          title: "Customer",
          status: "Status",
          statuses: { lead: "Lead", active: "Active", inactive: "Inactive" },
          name: "Legal name",
          document: "Tax ID",
          segment: "Segment",
          responsible: "Owner",
          city: "City",
          notes: "Notes",
          notLinked: "This contact has no customer record yet.",
          create: "Create customer",
          edit: "Edit customer",
        },
        history: {
          title: "Previous chats",
          empty: "No previous chats.",
          noAgent: "Unassigned",
        },
        buttons: {
          edit: "Edit contact",
        },
        extraInfo: "Other information",
      },
      ticketOptionsMenu: {
        delete: "Delete",
        transfer: "Transfer",
        confirmationModal: {
          title: "Delete chat #",
          titleFrom: "from contact ",
          message: "Attention! All chat's related messages will be lost.",
        },
        buttons: {
          delete: "Delete",
          cancel: "Cancel",
        },
      },
      confirmationModal: {
        buttons: {
          confirm: "Ok",
          cancel: "Cancel",
        },
      },
      messageInput: {
        recording: {
          label: "Audio",
          insecureContext:
            "Browsers only allow microphone access over a secure connection (HTTPS). Recording is unavailable when reaching the system by IP over plain HTTP.",
          unavailable: "Could not start the audio recorder.",
          tooShort: "Recording too short, nothing was sent.",
        },
      },
      editMessageModal: {
        title: "Edit message",
        field: "Message",
        timeLimit:
          "WhatsApp only allows editing messages sent a few minutes ago.",
        buttons: {
          cancel: "Cancel",
          save: "Save",
        },
      },
      messageOptionsMenu: {
        delete: "Delete",
        edit: "Edit",
        reply: "Reply",
        forward: "Forward",
        confirmationModal: {
          title: "Delete message?",
          message: "This action cannot be reverted.",
        },
      },
      backendErrors: {
        ERR_NO_OTHER_WHATSAPP:
          "There must be at lest one default WhatsApp connection.",
        ERR_NO_DEF_WAPP_FOUND:
          "No default WhatsApp found. Check connections page.",
        ERR_WAPP_NOT_INITIALIZED:
          "This WhatsApp session is not initialized. Check connections page.",
        ERR_WAPP_CHECK_CONTACT:
          "Could not check WhatsApp contact. Check connections page.",
        ERR_WAPP_INVALID_CONTACT: "This is not a valid whatsapp number.",
        ERR_WAPP_DOWNLOAD_MEDIA:
          "Could not download media from WhatsApp. Check connections page.",
        ERR_INVALID_CREDENTIALS: "Authentication error. Please try again.",
        ERR_SENDING_WAPP_MSG:
          "Error sending WhatsApp message. Check connections page.",
        ERR_DELETE_WAPP_MSG: "Couldn't delete message from WhatsApp.",
        ERR_OTHER_OPEN_TICKET:
          "There's already an open chat for this contact.",
        ERR_SESSION_EXPIRED: "Session expired. Please login.",
        ERR_USER_CREATION_DISABLED:
          "User creation was disabled by administrator.",
        ERR_NO_PERMISSION: "You don't have permission to access this resource.",
        ERR_DUPLICATED_CONTACT: "A contact with this number already exists.",
        ERR_NO_COMPANY_FOUND: "No company found with this ID.",
        ERR_DUPLICATED_COMPANY_DOCUMENT:
          "A company with this document already exists.",
        ERR_COMPANY_HAS_USERS:
          "Cannot delete a company that still has users linked to it.",
        ERR_NO_SETTING_FOUND: "No setting found with this ID.",
        ERR_NO_CONTACT_FOUND: "No contact found with this ID.",
        ERR_NO_TICKET_FOUND: "No chat found with this ID.",
        ERR_NO_USER_FOUND: "No user found with this ID.",
        ERR_NO_WAPP_FOUND: "No WhatsApp found with this ID.",
        ERR_CREATING_MESSAGE: "Error while creating message on database.",
        ERR_CREATING_TICKET: "Error while creating chat on database.",
        ERR_FETCH_WAPP_MSG:
          "Error fetching the message in WhtasApp, maybe it is too old.",
        ERR_QUEUE_COLOR_ALREADY_EXISTS:
          "This color is already in use, pick another one.",
        ERR_WAPP_GREETING_REQUIRED:
          "Greeting message is required if there is more than one queue.",
      },
    },
  },
};

export { messages };
